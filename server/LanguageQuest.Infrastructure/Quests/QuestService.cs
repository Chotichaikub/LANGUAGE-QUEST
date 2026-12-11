using System.Text.Json;
using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Learning;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Quests;

internal sealed partial class QuestService(
    LanguageQuestDbContext db,
    TimeProvider timeProvider,
    IAchievementService achievements,
    ILogger<QuestService> logger) : IQuestService
{
    private const int MaxConcurrencyRetries = 3;

    public async Task<Result<QuestDetailDto>> GetAsync(Guid userId, string questKey, CancellationToken cancellationToken)
    {
        var player = await FindPlayerAsync(userId, cancellationToken).ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        var progress = await db.PlayerQuests.AsNoTracking()
            .FirstOrDefaultAsync(pq => pq.PlayerId == player.PlayerId && pq.QuestId == quest.QuestId, cancellationToken)
            .ConfigureAwait(false);

        return BuildDetail(player, quest, progress, await MissingPrerequisitesAsync(player.PlayerId, quest, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<QuestDetailDto>> StartAsync(Guid userId, string questKey, CancellationToken cancellationToken)
    {
        var player = await FindPlayerAsync(userId, cancellationToken).ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        var progress = await db.PlayerQuests.AsNoTracking()
            .FirstOrDefaultAsync(pq => pq.PlayerId == player.PlayerId && pq.QuestId == quest.QuestId, cancellationToken)
            .ConfigureAwait(false);

        if (progress is { Status: QuestStatus.Failed })
        {
            // MVP2 M2.3: a new try after a failed one. The old try stays in QuestAttempts; step results start fresh.
            var tracked = await db.PlayerQuests.FirstAsync(pq => pq.PlayerQuestId == progress.PlayerQuestId, cancellationToken).ConfigureAwait(false);
            tracked.Restart(Now());
            db.PlayerQuestSteps.RemoveRange(await db.PlayerQuestSteps.Where(r => r.PlayerQuestId == tracked.PlayerQuestId).ToListAsync(cancellationToken).ConfigureAwait(false));
            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A concurrent start restarted it already: return the fresh state below.
                db.ChangeTracker.Clear();
            }

            progress = await db.PlayerQuests.AsNoTracking().FirstAsync(pq => pq.PlayerQuestId == tracked.PlayerQuestId, cancellationToken).ConfigureAwait(false);
            return BuildDetail(player, quest, progress, []);
        }

        if (progress is not null)
        {
            // Starting again is harmless (retried request): return the current state.
            return progress.Status == QuestStatus.Completed
                ? new Error(ErrorType.Conflict, "quest_already_completed", $"Quest {quest.QuestCode} is already completed.")
                : BuildDetail(player, quest, progress, []);
        }

        var missing = await MissingPrerequisitesAsync(player.PlayerId, quest, cancellationToken).ConfigureAwait(false);
        if (QuestAvailability.Resolve(player.PlayerLevel, quest.ZoneRequiredLevel, null, quest.Prerequisites.Count, quest.Prerequisites.Count - missing.Count) == QuestStatus.Locked)
        {
            return new Error(ErrorType.Conflict, "quest_locked", missing.Count > 0
                ? $"Quest {quest.QuestCode} needs {string.Join(", ", missing)} first."
                : $"Quest {quest.QuestCode} needs player level {quest.ZoneRequiredLevel}.");
        }

        if (quest.Steps.Count == 0)
        {
            return new Error(ErrorType.Unavailable, "quest_unavailable", $"Quest {quest.QuestCode} has no steps yet.");
        }

        db.PlayerQuests.Add(PlayerQuest.Start(player.PlayerId, quest.QuestId, Now()));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // A concurrent start already inserted the row (unique PlayerId+QuestId): use it.
            db.ChangeTracker.Clear();
        }

        progress = await db.PlayerQuests.AsNoTracking()
            .FirstAsync(pq => pq.PlayerId == player.PlayerId && pq.QuestId == quest.QuestId, cancellationToken)
            .ConfigureAwait(false);
        return BuildDetail(player, quest, progress, []);
    }

    public async Task<Result<StepResultDto>> SubmitStepAsync(
        Guid userId, string questKey, int stepOrder, SubmitStepRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var player = await FindPlayerAsync(userId, cancellationToken).ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        var step = quest.Steps.FirstOrDefault(s => s.StepOrder == stepOrder);
        if (step is null)
        {
            return new Error(ErrorType.NotFound, "step_not_found", $"Quest {quest.QuestCode} has no step {stepOrder}.");
        }

        var progress = await db.PlayerQuests
            .FirstOrDefaultAsync(pq => pq.PlayerId == player.PlayerId && pq.QuestId == quest.QuestId, cancellationToken)
            .ConfigureAwait(false);
        if (progress is null)
        {
            return new Error(ErrorType.Conflict, "quest_not_started", $"Start quest {quest.QuestCode} first.");
        }

        if (progress.Status == QuestStatus.Completed)
        {
            return new Error(ErrorType.Conflict, "quest_already_completed", $"Quest {quest.QuestCode} is already completed.");
        }

        if (progress.Status == QuestStatus.Failed)
        {
            return new Error(ErrorType.Conflict, "quest_failed", $"The last try of {quest.QuestCode} did not pass. Start it again.");
        }

        if (stepOrder < progress.CurrentStepOrder)
        {
            // Retried request for a step that was already passed: report success, change nothing.
            return StepResult(stepOrder, passed: true, alreadyPassed: true, null, null, progress, quest);
        }

        if (stepOrder > progress.CurrentStepOrder)
        {
            return new Error(ErrorType.Conflict, "step_out_of_order", $"Finish step {progress.CurrentStepOrder} first.");
        }

        var content = QuestStepContent.Parse(step.ContentJson);
        if (content is null)
        {
            LogInvalidStep(logger, quest.QuestCode, stepOrder);
            return new Error(ErrorType.Unavailable, "quest_unavailable", "This quest step is temporarily unavailable.");
        }

        StepEvaluation? evaluation;
        string? validationError = null;
        if (step.StepType == nameof(QuestStepType.RolePlay))
        {
            // M2.5: the step is passed with a finished conversation (scored turn by turn by the role-play service).
            if (!Guid.TryParse(request.ConversationId, out var conversationId))
            {
                return Error.Validation("conversationId", "conversationId of a finished conversation is required (POST /api/v1/ai/conversations).");
            }

            var conversation = await db.AiConversations
                .FirstOrDefaultAsync(c => c.AiConversationId == conversationId && c.PlayerId == player.PlayerId
                    && c.PlayerQuestId == progress.PlayerQuestId && c.StepOrder == stepOrder, cancellationToken)
                .ConfigureAwait(false);
            if (conversation is null)
            {
                return new Error(ErrorType.NotFound, "conversation_not_found", "No conversation of this quest step has this id.");
            }

            if (conversation.Status != Domain.Ai.ConversationStatus.Completed)
            {
                return new Error(ErrorType.Conflict, "conversation_not_finished", "Finish the conversation before submitting it.");
            }

            if (conversation.Submitted)
            {
                return new Error(ErrorType.Conflict, "conversation_used", "This conversation was already submitted. Start a new one.");
            }

            evaluation = Application.Ai.RolePlayRules.Summarize(Application.Ai.RolePlayRules.Deserialize(conversation.ResultsJson), conversation.TurnCount);
            conversation.MarkSubmitted(Now());
        }
        else
        {
            (evaluation, validationError) = content.Evaluate(step.StepType, request, ShuffleSeed(quest.QuestCode, stepOrder));
        }

        if (evaluation is null)
        {
            return Error.Validation("answer", validationError ?? "Invalid answer.");
        }

        progress.RecordAttempt(stepOrder, evaluation.Passed);

        // MVP2: best score and dimensions per step (no answer text is stored).
        var stepResult = await db.PlayerQuestSteps
            .FirstOrDefaultAsync(r => r.PlayerQuestId == progress.PlayerQuestId && r.StepOrder == stepOrder, cancellationToken)
            .ConfigureAwait(false);
        if (stepResult is null)
        {
            stepResult = PlayerQuestStep.Start(progress.PlayerQuestId, stepOrder);
            db.PlayerQuestSteps.Add(stepResult);
        }

        stepResult.RecordAttempt(evaluation.Passed, evaluation.FinalScore, System.Text.Json.JsonSerializer.Serialize(evaluation.FinalDimensions), Now());

        // Learning engine (Phase 6): skills, mistakes and new words — saved in the same transaction.
        var answerText = step.StepType is "MultipleChoice" or "Listening"
            ? content.Options?.FirstOrDefault(o => o.Id == request.OptionId?.Trim())?.Text
            : step.StepType is "Speaking" or "Writing" ? request.Text : null;
        await LearningRecorder.RecordQuestStepAsync(db, player.PlayerId, quest.LanguageId, quest.QuestId, stepOrder,
            step.StepType, content, evaluation.Passed, evaluation.FinalScore, evaluation.FinalDimensions, answerText, Now(), cancellationToken).ConfigureAwait(false);

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new Error(ErrorType.Conflict, "concurrent_update", "The quest was updated by another request. Reload and try again.");
        }

        return StepResult(stepOrder, evaluation.Passed, alreadyPassed: false, evaluation.FeedbackTh, evaluation.SampleAnswer, progress, quest) with
        {
            Score = evaluation.FinalScore,
            Dimensions = [.. evaluation.FinalDimensions.Select(d => new DimensionScoreDto(d.Key, d.Value))],
        };
    }

    public async Task<Result<StepResultDto>> SubmitStepByKeyAsync(
        Guid userId, string questKey, string stepKey, SubmitStepRequest request, CancellationToken cancellationToken)
    {
        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        var step = quest.Steps.FirstOrDefault(s => s.StepKey.Length > 0 && string.Equals(s.StepKey, stepKey?.Trim(), StringComparison.Ordinal));
        return step is null
            ? new Error(ErrorType.NotFound, "step_not_found", $"Quest {quest.QuestCode} has no step '{stepKey}'.")
            : await SubmitStepAsync(userId, questKey, step.StepOrder, request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<IReadOnlyList<QuestAttemptDto>>> GetAttemptsAsync(Guid userId, string questKey, CancellationToken cancellationToken)
    {
        var player = await FindPlayerAsync(userId, cancellationToken).ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        var rows = await db.QuestAttempts.AsNoTracking()
            .Where(a => a.PlayerId == player.PlayerId && a.QuestId == quest.QuestId)
            .OrderBy(a => a.AttemptNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(a => new QuestAttemptDto(a.AttemptNumber, a.StartedAt, a.FinishedAt, a.Score, a.PassScore, a.Passed, a.MistakeCount, a.ContentVersion,
            [.. (JsonSerializer.Deserialize<Dictionary<string, int>>(a.DimensionsJson) ?? []).Select(d => new DimensionScoreDto(d.Key, d.Value))])).ToList();
    }

    public async Task<Result<QuestPathDto>> GetPathAsync(Guid userId, CancellationToken cancellationToken)
    {
        var player = await FindPlayerAsync(userId, cancellationToken).ConfigureAwait(false);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var quests = await db.Quests.AsNoTracking()
            .Where(q => q.IsActive && q.Location!.IsActive && q.Location.Zone!.IsActive && q.Language!.LanguageCode == Domain.Languages.Language.English)
            .Select(q => new
            {
                q.QuestId,
                q.QuestCode,
                q.Title,
                q.LevelCode,
                q.Location!.Zone!.ZoneCode,
                ZoneRequiredLevel = q.Location.Zone.RequiredLevel,
                ZoneSort = q.Location.Zone.SortOrder,
                q.ScenarioJson,
                q.SkillsJson,
                q.EstimatedMinutes,
                q.RewardExp,
                q.RewardCoins,
                q.IsCheckpoint,
                q.SortOrder,
                StepCount = q.Steps.Count,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var prerequisites = await db.QuestPrerequisites.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var progress = await db.PlayerQuests.AsNoTracking()
            .Where(pq => pq.PlayerId == player.PlayerId)
            .Select(pq => new { pq.QuestId, pq.Status, pq.Score })
            .ToDictionaryAsync(pq => pq.QuestId, cancellationToken)
            .ConfigureAwait(false);
        var codeById = quests.ToDictionary(q => q.QuestId, q => q.QuestCode);

        var items = quests
            // Within a level: the world order (HOME → SCHOOL → CITY → OFFICE …), then the quest's order in its zone.
            .OrderBy(q => q.LevelCode).ThenBy(q => q.ZoneSort).ThenBy(q => q.SortOrder).ThenBy(q => q.QuestCode, StringComparer.Ordinal)
            .Select(q =>
            {
                var required = prerequisites.Where(p => p.QuestId == q.QuestId).Select(p => p.RequiredQuestId).ToList();
                var missing = required.Where(r => !(progress.TryGetValue(r, out var p) && p.Status == QuestStatus.Completed))
                    .Select(r => codeById.GetValueOrDefault(r, r.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();
                progress.TryGetValue(q.QuestId, out var mine);
                var status = QuestAvailability.Resolve(player.PlayerLevel, q.ZoneRequiredLevel, mine?.Status, required.Count, required.Count - missing.Count);
                return new QuestPathItemDto(q.QuestCode, q.Title, q.LevelCode.ToString(), q.ZoneCode, ReadScenario(q.ScenarioJson)?.NpcRole,
                    q.EstimatedMinutes, q.RewardExp, q.RewardCoins, status.ToString(), q.StepCount > 0, q.IsCheckpoint, q.StepCount, mine?.Score,
                    ReadList(q.SkillsJson), missing);
            })
            .ToList();

        IReadOnlyList<QuestPathLevelDto> levels =
        [
            .. Enum.GetValues<CefrLevel>().Select(level =>
            {
                var inLevel = items.Where(i => i.LevelCode == level.ToString()).ToList();
                return new QuestPathLevelDto(level.ToString(), inLevel.Count(i => i.Status == nameof(QuestStatus.Completed)), inLevel.Count, inLevel);
            }),
        ];
        return new QuestPathDto(levels);
    }

    /// <summary>Same seed for showing and checking a step, so shuffled ids map back (see StepShuffle).</summary>
    private static string ShuffleSeed(string questCode, int stepOrder) =>
        questCode + "|" + stepOrder.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private async Task<IReadOnlyList<string>> MissingPrerequisitesAsync(Guid playerId, QuestRow quest, CancellationToken cancellationToken)
    {
        if (quest.Prerequisites.Count == 0) return [];
        var requiredIds = quest.Prerequisites.Select(p => p.QuestId).ToList();
        var completed = await db.PlayerQuests.AsNoTracking()
            .Where(pq => pq.PlayerId == playerId && requiredIds.Contains(pq.QuestId) && pq.Status == QuestStatus.Completed)
            .Select(pq => pq.QuestId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. quest.Prerequisites.Where(p => !completed.Contains(p.QuestId)).Select(p => p.QuestCode)];
    }

    private static IReadOnlyList<string> ReadList(string? json)
    {
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json ?? "[]") ?? [];
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }

    private static QuestScenarioDto? ReadScenario(string? json)
    {
        try
        {
            var s = System.Text.Json.JsonSerializer.Deserialize<QuestScenarioDto>(json ?? "{}", new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return s is null || (s.Location is null && s.NpcRole is null && s.NpcCode is null && s.Context is null) ? null : s;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public async Task<Result<QuestCompletionDto>> CompleteAsync(Guid userId, string questKey, CancellationToken cancellationToken)
    {
        var quest = await FindQuestAsync(questKey, cancellationToken).ConfigureAwait(false);
        if (quest is null)
        {
            return QuestNotFound(questKey);
        }

        for (int attempt = 1; attempt <= MaxConcurrencyRetries; attempt++)
        {
            db.ChangeTracker.Clear();
            var player = await db.Players
                .FirstOrDefaultAsync(p => p.UserId == userId && p.User!.IsActive, cancellationToken)
                .ConfigureAwait(false);
            if (player is null)
            {
                return PlayerNotFound();
            }

            var progress = await db.PlayerQuests
                .FirstOrDefaultAsync(pq => pq.PlayerId == player.PlayerId && pq.QuestId == quest.QuestId, cancellationToken)
                .ConfigureAwait(false);

            if (progress is { Status: QuestStatus.Completed })
            {
                return await AlreadyCompletedAsync(player, quest, progress, cancellationToken).ConfigureAwait(false);
            }

            if (progress is { Status: QuestStatus.Failed })
            {
                // Retried "complete" after a failed try: the same result again, nothing written.
                var last = await LastAttemptAsync(progress.PlayerQuestId, cancellationToken).ConfigureAwait(false);
                return WithAssessment(new QuestCompletionDto(quest.QuestCode, QuestStatus.Failed.ToString(), progress.Score ?? 0, 0, 0,
                    AlreadyCompleted: false, LeveledUp: false, Stats(player)), quest, last.Attempt, last.Steps);
            }

            if (progress is not { Status: QuestStatus.InProgress })
            {
                return new Error(ErrorType.Conflict, "quest_not_started", $"Start quest {quest.QuestCode} first.");
            }

            if (!progress.AllStepsPassed(quest.Steps.Count))
            {
                return new Error(ErrorType.Conflict, "steps_incomplete",
                    $"Pass all {quest.Steps.Count} steps first (next: step {progress.CurrentStepOrder}).");
            }

            // MVP2 M2.3: assess the try (score vs pass score, dimensions from the first tries) and keep it as an attempt.
            var now = Now();
            var score = QuestScoring.Score(progress.MistakeCount);
            var passScore = quest.PassScore > 0 ? quest.PassScore : QuestScoring.DefaultPassScore;
            var stepResults = await db.PlayerQuestSteps.AsNoTracking()
                .Where(r => r.PlayerQuestId == progress.PlayerQuestId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var dimensions = QuestAssessment.Dimensions(quest.Steps.Select(st => (st.StepOrder, st.StepType)).ToList(),
                stepResults.Select(r => (r.StepOrder, r.FirstDimensionsJson)).ToList());
            int attemptNumber = await db.QuestAttempts.CountAsync(a => a.PlayerQuestId == progress.PlayerQuestId, cancellationToken).ConfigureAwait(false) + 1;
            var attemptRow = QuestAttempt.Record(progress.PlayerQuestId, player.PlayerId, quest.QuestId, attemptNumber,
                progress.StartedAt ?? now, now, score, passScore, progress.MistakeCount, JsonSerializer.Serialize(dimensions), quest.ContentVersion);
            db.QuestAttempts.Add(attemptRow);

            bool leveledUp = false;
            if (attemptRow.Passed)
            {
                // One SaveChanges = one transaction: quest completed + attempt + player reward + ledger row, or nothing.
                progress.Complete(score, now);
                leveledUp = player.GrantReward(quest.RewardExp, quest.RewardCoins);
                db.RewardTransactions.Add(RewardTransaction.ForQuest(player.PlayerId, quest.QuestId, quest.RewardExp, quest.RewardCoins, now));
            }
            else
            {
                progress.Fail(score, now);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException ex)
            {
                // Concurrency (row versions) or a unique index (reward ledger, attempt number): another request got there first.
                // Re-read; the next attempt returns the stored result or retries with fresh player values.
                LogCompletionRetry(logger, quest.QuestCode, attempt, ex.GetType().Name);
                continue;
            }

            var stats = Stats(player);
            if (!attemptRow.Passed)
            {
                LogQuestFailed(logger, player.PlayerId, quest.QuestCode, score, passScore);
                return WithAssessment(new QuestCompletionDto(quest.QuestCode, QuestStatus.Failed.ToString(), score, 0, 0,
                    AlreadyCompleted: false, LeveledUp: false, stats), quest, attemptRow, stepResults);
            }

            LogQuestCompleted(logger, player.PlayerId, quest.QuestCode, score, quest.RewardExp, quest.RewardCoins);
            var earned = await achievements.EvaluateAsync(player.PlayerId, cancellationToken).ConfigureAwait(false);
            return WithAssessment(new QuestCompletionDto(
                quest.QuestCode,
                QuestStatus.Completed.ToString(),
                score,
                quest.RewardExp,
                quest.RewardCoins,
                AlreadyCompleted: false,
                leveledUp || (earned.Player?.PlayerLevel ?? 0) > stats.PlayerLevel,
                earned.Player ?? stats)
            {
                NewAchievements = earned.Earned,
            }, quest, attemptRow, stepResults);
        }

        return new Error(ErrorType.Conflict, "concurrent_update", "The quest is being updated by another request. Try again.");
    }

    private async Task<Result<QuestCompletionDto>> AlreadyCompletedAsync(
        Player player, QuestRow quest, PlayerQuest progress, CancellationToken cancellationToken)
    {
        var reward = await db.RewardTransactions.AsNoTracking()
            .Where(r => r.PlayerId == player.PlayerId && r.QuestId == quest.QuestId && r.Source == RewardTransaction.QuestCompletionSource)
            .Select(r => new { r.Exp, r.Coins })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var last = await LastAttemptAsync(progress.PlayerQuestId, cancellationToken).ConfigureAwait(false);
        return WithAssessment(new QuestCompletionDto(
            quest.QuestCode,
            QuestStatus.Completed.ToString(),
            progress.Score ?? 0,
            reward?.Exp ?? 0,
            reward?.Coins ?? 0,
            AlreadyCompleted: true,
            LeveledUp: false,
            Stats(player)), quest, last.Attempt, last.Steps);
    }

    private async Task<(QuestAttempt? Attempt, List<PlayerQuestStep> Steps)> LastAttemptAsync(long playerQuestId, CancellationToken cancellationToken)
    {
        var attempt = await db.QuestAttempts.AsNoTracking()
            .Where(a => a.PlayerQuestId == playerQuestId)
            .OrderByDescending(a => a.AttemptNumber)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var steps = await db.PlayerQuestSteps.AsNoTracking().Where(r => r.PlayerQuestId == playerQuestId).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (attempt, steps);
    }

    /// <summary>MVP2 M2.3: adds the assessment (pass score, dimensions, strengths, tips, model answers) to a result.</summary>
    private static QuestCompletionDto WithAssessment(QuestCompletionDto dto, QuestRow quest, QuestAttempt? attempt, IReadOnlyList<PlayerQuestStep> steps)
    {
        if (attempt is null)
        {
            // Completed before M2.3 (no attempt row): only the MVP1 fields.
            return dto with { Passed = dto.Status == nameof(QuestStatus.Completed), PassScore = quest.PassScore };
        }

        var dims = JsonSerializer.Deserialize<Dictionary<string, int>>(attempt.DimensionsJson) ?? [];
        var firstScores = steps.ToDictionary(r => r.StepOrder, r => r.FirstScore ?? r.BestScore);
        var review = new List<ReviewItemDto>();
        foreach (var step in quest.Steps)
        {
            if (QuestAssessment.IsGraded(step.StepType) && firstScores.TryGetValue(step.StepOrder, out var first) && first < QuestAssessment.ReviewBelow
                && QuestStepContent.Parse(step.ContentJson) is { } content && QuestAssessment.ModelAnswer(step.StepType, content) is { } model)
            {
                review.Add(new ReviewItemDto(step.StepOrder, step.Instruction, model));
            }
        }

        return dto with
        {
            Passed = attempt.Passed,
            PassScore = attempt.PassScore,
            AttemptNumber = attempt.AttemptNumber,
            IsCheckpoint = quest.IsCheckpoint,
            Dimensions = [.. dims.Select(d => new DimensionScoreDto(d.Key, d.Value))],
            StrengthsTh = QuestAssessment.Strengths(dims),
            TipsTh = QuestAssessment.Tips(dims),
            Review = review,
        };
    }

    private Result<QuestDetailDto> BuildDetail(PlayerRow player, QuestRow quest, PlayerQuest? progress, IReadOnlyList<string> missingPrerequisites)
    {
        var steps = new List<QuestStepDto>(quest.Steps.Count);
        foreach (var step in quest.Steps)
        {
            var content = QuestStepContent.Parse(step.ContentJson);
            if (content is null)
            {
                LogInvalidStep(logger, quest.QuestCode, step.StepOrder);
                return new Error(ErrorType.Unavailable, "quest_unavailable", "This quest is temporarily unavailable.");
            }

            steps.Add(content.ToClient(step.StepOrder, step.StepType, step.Instruction, step.StepKey, ShuffleSeed(quest.QuestCode, step.StepOrder)));
        }

        var status = QuestAvailability.Resolve(player.PlayerLevel, quest.ZoneRequiredLevel, progress?.Status,
            quest.Prerequisites.Count, quest.Prerequisites.Count - missingPrerequisites.Count);
        return new QuestDetailDto(
            quest.QuestId,
            quest.QuestCode,
            quest.Title,
            quest.Description,
            quest.LevelCode,
            quest.QuestType,
            quest.ZoneCode,
            quest.LocationCode,
            quest.RewardExp,
            quest.RewardCoins,
            status.ToString(),
            progress?.CurrentStepOrder ?? 0,
            progress?.MistakeCount ?? 0,
            progress?.Score,
            progress is { Status: QuestStatus.InProgress } && progress.AllStepsPassed(quest.Steps.Count),
            steps)
        {
            Objectives = ReadList(quest.ObjectivesJson),
            Skills = ReadList(quest.SkillsJson),
            Scenario = ReadScenario(quest.ScenarioJson),
            EstimatedMinutes = quest.EstimatedMinutes,
            PassScore = quest.PassScore,
            IsCheckpoint = quest.IsCheckpoint,
            Prerequisites = [.. quest.Prerequisites.Select(p => p.QuestCode)],
            MissingPrerequisites = missingPrerequisites,
        };
    }

    private static StepResultDto StepResult(
        int stepOrder, bool passed, bool alreadyPassed, string? feedback, string? sample, PlayerQuest progress, QuestRow quest) => new(
        stepOrder,
        passed,
        alreadyPassed,
        feedback,
        sample,
        progress.CurrentStepOrder,
        progress.MistakeCount,
        progress.Status == QuestStatus.InProgress && progress.AllStepsPassed(quest.Steps.Count));

    private static PlayerStatsDto Stats(Player player) =>
        new(player.PlayerLevel, player.TotalExp, player.Coins, PlayerLevels.ExpRequiredFor(player.PlayerLevel + 1));

    private async Task<PlayerRow?> FindPlayerAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await db.Players.AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => new PlayerRow(p.PlayerId, p.PlayerLevel))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<QuestRow?> FindQuestAsync(string questKey, CancellationToken cancellationToken)
    {
        var key = (questKey ?? string.Empty).Trim();
        if (key.Length is 0 or > Quest.CodeMaxLength)
        {
            return null;
        }

        var query = db.Quests.AsNoTracking().Where(q => q.IsActive && q.Location!.IsActive && q.Location.Zone!.IsActive);
        if (int.TryParse(key, out var id))
        {
            query = query.Where(q => q.QuestId == id);
        }
        else
        {
            var code = key.ToUpperInvariant();
            query = query.Where(q => q.QuestCode == code || q.LegacyCode == code); // MVP1 codes still work
        }

        var row = await query
            .Select(q => new
            {
                q.QuestId,
                q.QuestCode,
                q.LanguageId,
                q.Title,
                q.Description,
                q.LevelCode,
                q.QuestType,
                ZoneCode = q.Location!.Zone!.ZoneCode,
                ZoneRequiredLevel = q.Location.Zone.RequiredLevel,
                q.Location.LocationCode,
                q.RewardExp,
                q.RewardCoins,
                q.ObjectivesJson,
                q.SkillsJson,
                q.ScenarioJson,
                q.EstimatedMinutes,
                q.PassScore,
                q.IsCheckpoint,
                q.ContentVersion,
                Steps = q.Steps.OrderBy(s => s.StepOrder)
                    .Select(s => new { s.StepOrder, s.StepType, s.Instruction, s.ContentJson, s.StepKey })
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return null;
        }

        var prerequisites = await db.QuestPrerequisites.AsNoTracking()
            .Where(p => p.QuestId == row.QuestId)
            .Join(db.Quests, p => p.RequiredQuestId, q => q.QuestId, (p, q) => new PrerequisiteRow(q.QuestId, q.QuestCode))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new QuestRow(
                row.QuestId,
                row.QuestCode,
                row.LanguageId,
                row.Title,
                row.Description,
                row.LevelCode.ToString(),
                row.QuestType.ToString(),
                row.ZoneCode,
                row.ZoneRequiredLevel,
                row.LocationCode,
                row.RewardExp,
                row.RewardCoins,
                [.. row.Steps.Select(s => new StepRow(s.StepOrder, s.StepType.ToString(), s.Instruction, s.ContentJson, s.StepKey))])
        {
            ObjectivesJson = row.ObjectivesJson,
            SkillsJson = row.SkillsJson,
            ScenarioJson = row.ScenarioJson,
            EstimatedMinutes = row.EstimatedMinutes,
            PassScore = row.PassScore,
            IsCheckpoint = row.IsCheckpoint,
            ContentVersion = row.ContentVersion,
            Prerequisites = prerequisites,
        };
    }

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static Error PlayerNotFound() => new(ErrorType.NotFound, "player_not_found", "No player exists for this account.");

    private static Error QuestNotFound(string key) => new(ErrorType.NotFound, "quest_not_found", $"Quest '{key}' does not exist.");

    private sealed record PlayerRow(Guid PlayerId, int PlayerLevel);

    private sealed record StepRow(int StepOrder, string StepType, string Instruction, string ContentJson, string StepKey);

    private sealed record PrerequisiteRow(int QuestId, string QuestCode);

    private sealed record QuestRow(
        int QuestId,
        string QuestCode,
        int LanguageId,
        string Title,
        string? Description,
        string LevelCode,
        string QuestType,
        string ZoneCode,
        int ZoneRequiredLevel,
        string LocationCode,
        int RewardExp,
        int RewardCoins,
        IReadOnlyList<StepRow> Steps)
    {
        public string ObjectivesJson { get; init; } = "[]";

        public string SkillsJson { get; init; } = "[]";

        public string ScenarioJson { get; init; } = "{}";

        public int EstimatedMinutes { get; init; }

        public int PassScore { get; init; }

        public bool IsCheckpoint { get; init; }

        public int ContentVersion { get; init; } = 1;

        public IReadOnlyList<PrerequisiteRow> Prerequisites { get; init; } = [];
    }

    [LoggerMessage(EventId = 3001, Level = LogLevel.Error, Message = "Quest {QuestCode} step {StepOrder} has invalid ContentJson.")]
    private static partial void LogInvalidStep(ILogger logger, string questCode, int stepOrder);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Information, Message = "Quest completion for {QuestCode} retried (attempt {Attempt}, {Reason}).")]
    private static partial void LogCompletionRetry(ILogger logger, string questCode, int attempt, string reason);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Information, Message = "Player {PlayerId} did not pass {QuestCode}: score {Score} < {PassScore}.")]
    private static partial void LogQuestFailed(ILogger logger, Guid playerId, string questCode, int score, int passScore);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Information, Message = "Player {PlayerId} completed {QuestCode}: score {Score}, +{Exp} EXP, +{Coins} coins.")]
    private static partial void LogQuestCompleted(ILogger logger, Guid playerId, string questCode, int score, int exp, int coins);
}
