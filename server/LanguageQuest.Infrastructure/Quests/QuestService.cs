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

        return BuildDetail(player, quest, progress);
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

        if (progress is not null)
        {
            // Starting again is harmless (retried request): return the current state.
            return progress.Status == QuestStatus.Completed
                ? new Error(ErrorType.Conflict, "quest_already_completed", $"Quest {quest.QuestCode} is already completed.")
                : BuildDetail(player, quest, progress);
        }

        if (QuestAvailability.Resolve(player.PlayerLevel, quest.ZoneRequiredLevel, null) == QuestStatus.Locked)
        {
            return new Error(ErrorType.Conflict, "quest_locked",
                $"Quest {quest.QuestCode} needs player level {quest.ZoneRequiredLevel}.");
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
        return BuildDetail(player, quest, progress);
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

        var (evaluation, validationError) = content.Evaluate(step.StepType, request);
        if (evaluation is null)
        {
            return Error.Validation("answer", validationError ?? "Invalid answer.");
        }

        progress.RecordAttempt(stepOrder, evaluation.Passed);

        // Learning engine (Phase 6): skills, mistakes and new words — saved in the same transaction.
        var answerText = step.StepType == "MultipleChoice"
            ? content.Options?.FirstOrDefault(o => o.Id == request.OptionId?.Trim())?.Text
            : request.Text;
        await LearningRecorder.RecordQuestStepAsync(db, player.PlayerId, quest.LanguageId, quest.QuestId, stepOrder,
            step.StepType, content, evaluation.Passed, answerText, Now(), cancellationToken).ConfigureAwait(false);

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new Error(ErrorType.Conflict, "concurrent_update", "The quest was updated by another request. Reload and try again.");
        }

        return StepResult(stepOrder, evaluation.Passed, alreadyPassed: false, evaluation.FeedbackTh, evaluation.SampleAnswer, progress, quest);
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

            if (progress is not { Status: QuestStatus.InProgress })
            {
                return new Error(ErrorType.Conflict, "quest_not_started", $"Start quest {quest.QuestCode} first.");
            }

            if (!progress.AllStepsPassed(quest.Steps.Count))
            {
                return new Error(ErrorType.Conflict, "steps_incomplete",
                    $"Pass all {quest.Steps.Count} steps first (next: step {progress.CurrentStepOrder}).");
            }

            // One SaveChanges = one transaction: quest completed + player reward + ledger row, or nothing.
            var now = Now();
            var score = QuestScoring.Score(progress.MistakeCount);
            progress.Complete(score, now);
            var leveledUp = player.GrantReward(quest.RewardExp, quest.RewardCoins);
            db.RewardTransactions.Add(RewardTransaction.ForQuest(player.PlayerId, quest.QuestId, quest.RewardExp, quest.RewardCoins, now));

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException ex)
            {
                // Concurrency (row versions) or the unique reward index: another request got there first.
                // Re-read; the next attempt returns AlreadyCompleted or retries with fresh player values.
                LogCompletionRetry(logger, quest.QuestCode, attempt, ex.GetType().Name);
                continue;
            }

            LogQuestCompleted(logger, player.PlayerId, quest.QuestCode, score, quest.RewardExp, quest.RewardCoins);
            var stats = Stats(player);
            var earned = await achievements.EvaluateAsync(player.PlayerId, cancellationToken).ConfigureAwait(false);
            return new QuestCompletionDto(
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
            };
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

        return new QuestCompletionDto(
            quest.QuestCode,
            QuestStatus.Completed.ToString(),
            progress.Score ?? 0,
            reward?.Exp ?? 0,
            reward?.Coins ?? 0,
            AlreadyCompleted: true,
            LeveledUp: false,
            Stats(player));
    }

    private Result<QuestDetailDto> BuildDetail(PlayerRow player, QuestRow quest, PlayerQuest? progress)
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

            steps.Add(content.ToClient(step.StepOrder, step.StepType, step.Instruction));
        }

        var status = QuestAvailability.Resolve(player.PlayerLevel, quest.ZoneRequiredLevel, progress?.Status);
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
            steps);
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
            query = query.Where(q => q.QuestCode == code);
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
                Steps = q.Steps.OrderBy(s => s.StepOrder)
                    .Select(s => new { s.StepOrder, s.StepType, s.Instruction, s.ContentJson })
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row is null
            ? null
            : new QuestRow(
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
                [.. row.Steps.Select(s => new StepRow(s.StepOrder, s.StepType.ToString(), s.Instruction, s.ContentJson))]);
    }

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static Error PlayerNotFound() => new(ErrorType.NotFound, "player_not_found", "No player exists for this account.");

    private static Error QuestNotFound(string key) => new(ErrorType.NotFound, "quest_not_found", $"Quest '{key}' does not exist.");

    private sealed record PlayerRow(Guid PlayerId, int PlayerLevel);

    private sealed record StepRow(int StepOrder, string StepType, string Instruction, string ContentJson);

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
        IReadOnlyList<StepRow> Steps);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Error, Message = "Quest {QuestCode} step {StepOrder} has invalid ContentJson.")]
    private static partial void LogInvalidStep(ILogger logger, string questCode, int stepOrder);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Information, Message = "Quest completion for {QuestCode} retried (attempt {Attempt}, {Reason}).")]
    private static partial void LogCompletionRetry(ILogger logger, string questCode, int attempt, string reason);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Information, Message = "Player {PlayerId} completed {QuestCode}: score {Score}, +{Exp} EXP, +{Coins} coins.")]
    private static partial void LogQuestCompleted(ILogger logger, Guid playerId, string questCode, int score, int exp, int coins);
}
