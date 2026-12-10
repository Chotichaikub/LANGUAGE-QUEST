using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Learning;

/// <summary>
/// Adds learning records for a checked quest step to the current unit of work, so they are saved in the
/// same transaction as the quest progress (never one without the other).
/// </summary>
internal static class LearningRecorder
{
    public static async Task RecordQuestStepAsync(
        LanguageQuestDbContext db,
        Guid playerId,
        int languageId,
        int questId,
        int stepOrder,
        string stepType,
        QuestStepContent content,
        bool passed,
        int score,
        IReadOnlyDictionary<string, int>? dimensions,
        string? answer,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        // MVP2 M2.3: the step's rubric score (not just pass/fail) feeds each skill it measures.
        var measured = LearningRules.Measure(stepType, score, dimensions, content.MistakeType);
        foreach (var (skill, value) in measured)
        {
            db.PlayerProgressRecords.Add(PlayerProgress.Record(playerId, languageId, skill, value, LearningSource.Quest, nowUtc));
        }

        var skills = LearningRules.SkillsFor(stepType);

        if (!passed)
        {
            db.PlayerMistakes.Add(PlayerMistake.Create(
                playerId,
                LearningRules.MistakeFor(stepType, content.MistakeType),
                skills.Count > 0 ? skills[0] : SkillType.Vocabulary,
                LearningSource.Quest,
                questId,
                stepOrder,
                vocabularyId: null,
                answer,
                nowUtc));
            return;
        }

        // A passed vocabulary step introduces its words into the player's review deck.
        if (stepType == "Vocabulary" && content.Words is { Count: > 0 } words)
        {
            var texts = words.Select(w => w.Word.Trim().ToLowerInvariant()).Distinct().ToList();
            var ids = await db.VocabularyEntries
                .Where(v => v.LanguageId == languageId && v.IsActive && texts.Contains(v.Word))
                .Select(v => v.VocabularyId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var known = await db.PlayerVocabularies
                .Where(pv => pv.PlayerId == playerId && ids.Contains(pv.VocabularyId))
                .Select(pv => pv.VocabularyId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var id in ids.Except(known))
            {
                db.PlayerVocabularies.Add(PlayerVocabulary.Introduce(playerId, id, nowUtc));
            }
        }
    }
}
