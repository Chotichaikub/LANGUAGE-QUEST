using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Learning;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Learning;

internal sealed class LearningService(LanguageQuestDbContext db, TimeProvider timeProvider, IAchievementService achievements) : ILearningService
{
    private const int MaxRecommendedQuests = 3;

    public async Task<Result<IReadOnlyList<VocabularyDto>>> GetVocabularyAsync(VocabularyFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var languageCode = string.IsNullOrWhiteSpace(filter.LanguageCode) ? Language.English : filter.LanguageCode.Trim().ToLowerInvariant();
        var language = await db.Languages.AsNoTracking()
            .Where(l => l.LanguageCode == languageCode)
            .Select(l => new { l.LanguageId, l.IsActive })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (language is not { IsActive: true })
        {
            return Error.Validation("languageCode", language is null ? $"Unknown language '{languageCode}'." : $"Language '{languageCode}' is not available yet.");
        }

        var query = db.VocabularyEntries.AsNoTracking().Where(v => v.LanguageId == language.LanguageId && v.IsActive);
        if (!string.IsNullOrWhiteSpace(filter.LevelCode))
        {
            if (!Enum.TryParse<CefrLevel>(filter.LevelCode.Trim(), ignoreCase: true, out var level) || !Enum.IsDefined(level)
                || int.TryParse(filter.LevelCode, out _))
            {
                return Error.Validation("levelCode", $"levelCode must be one of: {string.Join(", ", Enum.GetNames<CefrLevel>())}.");
            }

            query = query.Where(v => v.LevelCode == level);
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim().ToLowerInvariant();
            query = query.Where(v => v.Category.ToLower() == category);
        }

        var rows = await query.OrderBy(v => v.VocabularyId).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<VocabularyDto> result = [.. rows.Select(ToDto)];
        return Result<IReadOnlyList<VocabularyDto>>.Success(result);
    }

    public async Task<Result<ReviewQueueDto>> GetReviewQueueAsync(Guid userId, int limit, CancellationToken cancellationToken)
    {
        var playerId = await PlayerIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (playerId is null)
        {
            return PlayerNotFound();
        }

        var now = Now();
        var deck = db.PlayerVocabularies.AsNoTracking().Where(pv => pv.PlayerId == playerId && pv.Vocabulary!.IsActive);
        var dueCount = await deck.CountAsync(pv => pv.NextReviewAt <= now, cancellationToken).ConfigureAwait(false);
        DateTime? nextDue = await deck.Select(pv => (DateTime?)pv.NextReviewAt).MinAsync(cancellationToken).ConfigureAwait(false);

        var due = await deck
            .Where(pv => pv.NextReviewAt <= now)
            .OrderBy(pv => pv.NextReviewAt)
            .ThenBy(pv => pv.Box)
            .Take(LearningRules.ClampLimit(limit))
            .Select(pv => new { pv.Box, pv.NextReviewAt, pv.Vocabulary })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Distractors: other meanings of the same language (the bank is small in the MVP; page it when it grows).
        var languageIds = due.Select(d => d.Vocabulary!.LanguageId).Distinct().ToList();
        var pool = await db.VocabularyEntries.AsNoTracking()
            .Where(v => v.IsActive && languageIds.Contains(v.LanguageId))
            .Select(v => new { v.VocabularyId, v.LanguageId, v.MeaningTh })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = due.Select(d =>
        {
            var word = d.Vocabulary!;
            var distractors = pool
                .Where(p => p.LanguageId == word.LanguageId && p.VocabularyId != word.VocabularyId && p.MeaningTh != word.MeaningTh)
                .DistinctBy(p => p.MeaningTh)
                .OrderBy(_ => Random.Shared.Next())
                .Take(LearningRules.ReviewOptionCount - 1)
                .Select(p => new ReviewOptionDto(p.VocabularyId, p.MeaningTh));
            var options = distractors
                .Append(new ReviewOptionDto(word.VocabularyId, word.MeaningTh))
                .OrderBy(_ => Random.Shared.Next())
                .ToList();
            return new ReviewItemDto(word.VocabularyId, word.Word, word.Pronunciation, word.ExampleSentence, d.Box, d.NextReviewAt, options);
        }).ToList();

        return new ReviewQueueDto(dueCount, nextDue, items);
    }

    public async Task<Result<ReviewResultDto>> SubmitReviewAsync(Guid userId, ReviewAnswerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.VocabularyId <= 0 || request.ChosenVocabularyId <= 0)
        {
            return Error.Validation("vocabularyId", "vocabularyId and chosenVocabularyId are required.");
        }

        var playerId = await PlayerIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (playerId is null)
        {
            return PlayerNotFound();
        }

        var entry = await db.PlayerVocabularies
            .Include(pv => pv.Vocabulary)
            .FirstOrDefaultAsync(pv => pv.PlayerId == playerId && pv.VocabularyId == request.VocabularyId, cancellationToken)
            .ConfigureAwait(false);
        if (entry?.Vocabulary is null)
        {
            return new Error(ErrorType.NotFound, "word_not_learned", "This word is not in the player's review deck.");
        }

        var chosen = await db.VocabularyEntries.AsNoTracking()
            .Where(v => v.VocabularyId == request.ChosenVocabularyId && v.IsActive)
            .Select(v => new { v.MeaningTh })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (chosen is null)
        {
            return Error.Validation("chosenVocabularyId", "Unknown option.");
        }

        var word = entry.Vocabulary;
        var correct = request.ChosenVocabularyId == word.VocabularyId || chosen.MeaningTh == word.MeaningTh;
        var now = Now();

        entry.Review(correct, now);
        db.PlayerProgressRecords.Add(PlayerProgress.Record(playerId.Value, word.LanguageId, SkillType.GrammarVocabulary, correct ? 100 : 0, LearningSource.Review, now));
        if (!correct)
        {
            db.PlayerMistakes.Add(PlayerMistake.Create(playerId.Value, MistakeType.Vocabulary, SkillType.GrammarVocabulary,
                LearningSource.Review, questId: null, stepOrder: null, word.VocabularyId, chosen.MeaningTh, now));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var result = new ReviewResultDto(word.VocabularyId, correct, word.Word, word.MeaningTh, word.ExampleSentence, entry.Box, entry.MasteryScore, entry.NextReviewAt);
        var earned = await achievements.EvaluateAsync(playerId.Value, cancellationToken).ConfigureAwait(false);
        return result with { NewAchievements = earned.Earned };
    }

    public async Task<Result<LearningProgressDto>> GetProgressAsync(Guid userId, CancellationToken cancellationToken)
    {
        var playerId = await PlayerIdAsync(userId, cancellationToken).ConfigureAwait(false);
        return playerId is null
            ? PlayerNotFound()
            : await BuildProgressAsync(playerId.Value, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<IReadOnlyList<RecommendationDto>>> GetRecommendationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var player = await db.Players.AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => new { p.PlayerId, p.PlayerLevel })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var progress = await BuildProgressAsync(player.PlayerId, cancellationToken).ConfigureAwait(false);
        var result = new List<RecommendationDto>();
        if (progress.Vocabulary.Due > 0)
        {
            result.Add(new RecommendationDto("Review", null, "Vocabulary review",
                $"มีคำศัพท์ที่ถึงเวลาทบทวน {progress.Vocabulary.Due} คำ (กด R)", SkillType.GrammarVocabulary.ToString()));
        }

        // Candidates: active English quests with steps, unlocked for the player's level and not completed.
        var candidates = await db.Quests.AsNoTracking()
            .Where(q => q.IsActive && q.Location!.IsActive && q.Location.Zone!.IsActive
                        && q.Language!.LanguageCode == Language.English
                        && q.Steps.Any()
                        // MVP2: with prerequisites they decide (all completed); without, the zone level does.
                        && (db.QuestPrerequisites.Any(p => p.QuestId == q.QuestId)
                            ? db.QuestPrerequisites.Where(p => p.QuestId == q.QuestId).All(p =>
                                db.PlayerQuests.Any(pq => pq.PlayerId == player.PlayerId && pq.QuestId == p.RequiredQuestId && pq.Status == QuestStatus.Completed))
                            : q.Location.Zone.RequiredLevel <= player.PlayerLevel))
            .OrderBy(q => q.Location!.Zone!.SortOrder)
            .ThenBy(q => q.SortOrder)
            .Select(q => new
            {
                q.QuestId,
                q.QuestCode,
                q.Title,
                StepTypes = q.Steps.Select(s => s.StepType).ToList(),
                Status = db.PlayerQuests
                    .Where(pq => pq.PlayerId == player.PlayerId && pq.QuestId == q.QuestId)
                    .Select(pq => (QuestStatus?)pq.Status)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var open = candidates.Where(c => c.Status != QuestStatus.Completed).ToList();
        var skillScores = progress.Skills.ToDictionary(s => s.Skill, s => s);
        var weakest = LearningRules.WeakestFirst(progress.Skills).Where(s => s.Attempts > 0).Select(s => s.Skill).ToList();

        var ranked = open
            .Select(c =>
            {
                var trains = c.StepTypes.SelectMany(t => LearningRules.SkillsFor(t.ToString())).Select(s => s.ToString()).Distinct().ToList();
                var focus = weakest.FirstOrDefault(trains.Contains);
                var rank = c.Status == QuestStatus.InProgress ? -1 : focus is null ? weakest.Count : weakest.IndexOf(focus);
                return new { c.QuestCode, c.Title, c.Status, Focus = focus, Rank = rank };
            })
            .OrderBy(x => x.Rank)
            .Take(MaxRecommendedQuests);

        foreach (var q in ranked)
        {
            string reason;
            if (q.Status == QuestStatus.InProgress)
            {
                reason = "ทำเควสต์ที่ค้างไว้ให้จบ";
            }
            else if (q.Focus is not null && Enum.TryParse<SkillType>(q.Focus, out var skill))
            {
                reason = $"ฝึก{LearningRules.SkillNameTh(skill)} ซึ่งเป็นจุดที่ควรพัฒนา (คะแนน {skillScores[q.Focus].Score})";
            }
            else
            {
                reason = "เควสต์ถัดไปที่ทำได้";
            }

            result.Add(new RecommendationDto("Quest", q.QuestCode, q.Title, reason, q.Focus));
        }

        return result;
    }

    private async Task<LearningProgressDto> BuildProgressAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var skills = new List<SkillProgressDto>();
        foreach (var skill in Enum.GetValues<SkillType>())
        {
            var records = db.PlayerProgressRecords.AsNoTracking().Where(p => p.PlayerId == playerId && p.SkillType == skill);
            var attempts = await records.CountAsync(cancellationToken).ConfigureAwait(false);
            var recent = await records
                .OrderByDescending(p => p.RecordedAt)
                .ThenByDescending(p => p.ProgressId)
                .Take(LearningRules.ScoreWindow)
                .Select(p => p.Score)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            skills.Add(new SkillProgressDto(skill.ToString(), LearningRules.AverageScore(recent), attempts));
        }

        var now = Now();
        var deck = db.PlayerVocabularies.AsNoTracking().Where(pv => pv.PlayerId == playerId);
        var vocabulary = new VocabularySummaryDto(
            await deck.CountAsync(cancellationToken).ConfigureAwait(false),
            await deck.CountAsync(pv => pv.Box == SpacedRepetition.LastBox, cancellationToken).ConfigureAwait(false),
            await deck.CountAsync(pv => pv.NextReviewAt <= now, cancellationToken).ConfigureAwait(false));

        var since = now - LearningRules.MistakeWindow;
        var counts = await db.PlayerMistakes.AsNoTracking()
            .Where(m => m.PlayerId == playerId && m.CreatedAt >= since)
            .GroupBy(m => m.MistakeType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<MistakeSummaryDto> mistakes =
        [
            .. Enum.GetValues<MistakeType>()
                .Select(t => new MistakeSummaryDto(t.ToString(), counts.FirstOrDefault(c => c.Type == t)?.Count ?? 0))
                .OrderByDescending(m => m.Count),
        ];

        return new LearningProgressDto(skills, vocabulary, mistakes);
    }

    private Task<Guid?> PlayerIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Players.AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => (Guid?)p.PlayerId)
            .FirstOrDefaultAsync(cancellationToken);

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static Error PlayerNotFound() => new(ErrorType.NotFound, "player_not_found", "No player exists for this account.");

    private static VocabularyDto ToDto(Vocabulary v) =>
        new(v.VocabularyId, v.Word, v.Pronunciation, v.MeaningTh, v.ExampleSentence, v.AudioUrl, v.LevelCode.ToString(), v.Category);
}
