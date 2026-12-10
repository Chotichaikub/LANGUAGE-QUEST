using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Achievements;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Players;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Achievements;

/// <summary>
/// Achievements (Phase 8). Counts come from existing records (quests, deck, reviews, free talk); reaching a
/// target inserts a PlayerAchievements row and grants its EXP in the same SaveChanges. The unique
/// (PlayerId, AchievementId) index and the Players row version make double rewards impossible; on a conflict
/// the evaluation is simply retried with fresh data. A level-up can unlock LEVEL_2, so it repeats until stable.
/// </summary>
internal sealed partial class AchievementService(
    LanguageQuestDbContext db,
    TimeProvider time,
    ILogger<AchievementService> logger) : IAchievementService
{
    private const int MaxAttempts = 3;
    private const int MaxRounds = 5;

    public async Task<AchievementEvaluation> EvaluateAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var earned = new List<AchievementEarnedDto>();
        Player? player = null;
        for (int round = 0; round < MaxRounds; round++)
        {
            var (newOnes, current) = await EvaluateOnceAsync(playerId, cancellationToken).ConfigureAwait(false);
            if (current is not null) player = current;
            if (newOnes.Count == 0) break;
            earned.AddRange(newOnes);
        }

        return earned.Count == 0 || player is null
            ? AchievementEvaluation.None
            : new AchievementEvaluation(earned, Stats(player));
    }

    public async Task<Result<IReadOnlyList<AchievementDto>>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await PlayerIdAsync(userId, cancellationToken).ConfigureAwait(false) is not { } playerId) return PlayerNotFound();

        await EvaluateAsync(playerId, cancellationToken).ConfigureAwait(false);
        var counts = await CountsAsync(playerId, cancellationToken).ConfigureAwait(false);
        var achievements = await ActiveAsync(cancellationToken).ConfigureAwait(false);
        var earned = await db.PlayerAchievements.AsNoTracking()
            .Where(pa => pa.PlayerId == playerId)
            .ToDictionaryAsync(pa => pa.AchievementId, pa => pa.EarnedAt, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AchievementDto> list =
        [
            .. achievements.Select(a =>
            {
                var criterion = a.Criterion.ToString();
                bool has = earned.TryGetValue(a.AchievementId, out var at);
                return new AchievementDto(a.AchievementCode, a.AchievementName, a.NameTh, a.DescriptionTh, a.RewardExp, criterion,
                    a.Target, Math.Min(a.Target, AchievementRules.CountFor(criterion, counts)), has, has ? at : null);
            }),
        ];
        return Result<IReadOnlyList<AchievementDto>>.Success(list);
    }

    public async Task<Result<DashboardDto>> GetDashboardAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await PlayerIdAsync(userId, cancellationToken).ConfigureAwait(false) is not { } playerId) return PlayerNotFound();

        await EvaluateAsync(playerId, cancellationToken).ConfigureAwait(false);
        var player = await db.Players.AsNoTracking().FirstAsync(p => p.PlayerId == playerId, cancellationToken).ConfigureAwait(false);
        var counts = await CountsAsync(playerId, cancellationToken).ConfigureAwait(false);
        var questsAvailable = await db.Quests.AsNoTracking()
            .CountAsync(q => q.IsActive && db.QuestSteps.Any(s => s.QuestId == q.QuestId), cancellationToken)
            .ConfigureAwait(false);
        var total = await db.Achievements.AsNoTracking().CountAsync(a => a.IsActive, cancellationToken).ConfigureAwait(false);
        var earned = await db.PlayerAchievements.AsNoTracking()
            .CountAsync(pa => pa.PlayerId == playerId && db.Achievements.Any(a => a.AchievementId == pa.AchievementId && a.IsActive), cancellationToken)
            .ConfigureAwait(false);

        return new DashboardDto(player.CharacterName, Stats(player), counts.QuestsCompleted, questsAvailable, counts.WordsLearned,
            counts.WordsMastered, counts.ReviewsAnswered, counts.FreeTalksCompleted, earned, total);
    }

    private async Task<(IReadOnlyList<AchievementEarnedDto> Earned, Player? Player)> EvaluateOnceAsync(Guid playerId, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            db.ChangeTracker.Clear();
            var player = await db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId, cancellationToken).ConfigureAwait(false);
            if (player is null) return ([], null);

            var counts = await CountsAsync(playerId, cancellationToken, player.PlayerLevel).ConfigureAwait(false);
            var owned = await db.PlayerAchievements.AsNoTracking()
                .Where(pa => pa.PlayerId == playerId)
                .Select(pa => pa.AchievementId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var reached = (await ActiveAsync(cancellationToken).ConfigureAwait(false))
                .Where(a => !owned.Contains(a.AchievementId) && AchievementRules.IsReached(a.Criterion.ToString(), a.Target, counts))
                .ToList();
            if (reached.Count == 0) return ([], player);

            var now = time.GetUtcNow().UtcDateTime;
            foreach (var a in reached)
            {
                db.PlayerAchievements.Add(PlayerAchievement.Earn(playerId, a.AchievementId, a.RewardExp, now));
                player.GrantReward(a.RewardExp, 0);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException ex)
            {
                // Another request earned it or changed the player first: re-read and decide again.
                LogRetry(logger, playerId, attempt, ex.GetType().Name);
                continue;
            }

            foreach (var a in reached) LogEarned(logger, playerId, a.AchievementCode, a.RewardExp);
            return ([.. reached.Select(a => new AchievementEarnedDto(a.AchievementCode, a.AchievementName, a.NameTh, a.DescriptionTh, a.RewardExp))], player);
        }

        db.ChangeTracker.Clear();
        return ([], null); // gave up for now; the next evaluation will award it
    }

    private async Task<List<Achievement>> ActiveAsync(CancellationToken cancellationToken) =>
        await db.Achievements.AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.SortOrder).ThenBy(a => a.AchievementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private async Task<PlayerCounts> CountsAsync(Guid playerId, CancellationToken cancellationToken, int? level = null)
    {
        var playerLevel = level ?? await db.Players.AsNoTracking().Where(p => p.PlayerId == playerId).Select(p => p.PlayerLevel)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var quests = await db.PlayerQuests.AsNoTracking()
            .CountAsync(q => q.PlayerId == playerId && q.Status == QuestStatus.Completed, cancellationToken).ConfigureAwait(false);
        var learned = await db.PlayerVocabularies.AsNoTracking()
            .CountAsync(v => v.PlayerId == playerId, cancellationToken).ConfigureAwait(false);
        var mastered = await db.PlayerVocabularies.AsNoTracking()
            .CountAsync(v => v.PlayerId == playerId && v.Box >= SpacedRepetition.LastBox, cancellationToken).ConfigureAwait(false);
        var reviews = await db.PlayerProgressRecords.AsNoTracking()
            .CountAsync(p => p.PlayerId == playerId && p.Source == LearningSource.Review, cancellationToken).ConfigureAwait(false);
        var freeTalks = await db.AiUsages.AsNoTracking()
            .Where(u => u.PlayerId == playerId)
            .SumAsync(u => (int?)u.FreeTalksCompleted, cancellationToken).ConfigureAwait(false) ?? 0;
        return new PlayerCounts(quests, playerLevel, learned, mastered, reviews, freeTalks);
    }

    private async Task<Guid?> PlayerIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Players.AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => (Guid?)p.PlayerId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    private static PlayerStatsDto Stats(Player player) =>
        new(player.PlayerLevel, player.TotalExp, player.Coins, PlayerLevels.ExpRequiredFor(player.PlayerLevel + 1));

    private static Error PlayerNotFound() => new(ErrorType.NotFound, "player_not_found", "No player exists for this account.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Player {PlayerId} earned achievement {Code} (+{Exp} EXP)")]
    private static partial void LogEarned(ILogger logger, Guid playerId, string code, int exp);

    [LoggerMessage(Level = LogLevel.Information, Message = "Achievement evaluation for {PlayerId} retried (attempt {Attempt}, {Reason})")]
    private static partial void LogRetry(ILogger logger, Guid playerId, int attempt, string reason);
}
