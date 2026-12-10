using LanguageQuest.Application.Common;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Application.Achievements;

/// <summary>An achievement earned by the request that returned it (shown as a toast in the client).</summary>
public sealed record AchievementEarnedDto(string Code, string Name, string NameTh, string DescriptionTh, int RewardExp);

/// <param name="Criterion">QuestsCompleted | PlayerLevel | WordsLearned | WordsMastered | ReviewsAnswered | FreeTalksCompleted.</param>
/// <param name="Current">The player's count for the criterion, capped at <paramref name="Target"/>.</param>
public sealed record AchievementDto(
    string Code,
    string Name,
    string NameTh,
    string DescriptionTh,
    int RewardExp,
    string Criterion,
    int Target,
    int Current,
    bool Earned,
    DateTime? EarnedAt);

/// <summary>The player's counts for every criterion.</summary>
public sealed record PlayerCounts(
    int QuestsCompleted,
    int PlayerLevel,
    int WordsLearned,
    int WordsMastered,
    int ReviewsAnswered,
    int FreeTalksCompleted);

/// <summary>Learning dashboard (handoff §7 Progress): level, quests, vocabulary, practice, achievements.</summary>
public sealed record DashboardDto(
    string CharacterName,
    PlayerStatsDto Player,
    int QuestsCompleted,
    int QuestsAvailable,
    int WordsLearned,
    int WordsMastered,
    int ReviewsAnswered,
    int FreeTalksCompleted,
    int AchievementsEarned,
    int AchievementsTotal);

/// <param name="Player">The player's stats after the rewards; null when nothing was earned.</param>
public sealed record AchievementEvaluation(IReadOnlyList<AchievementEarnedDto> Earned, PlayerStatsDto? Player)
{
    public static readonly AchievementEvaluation None = new([], null);
}

public interface IAchievementService
{
    /// <summary>
    /// Awards every active achievement the player has reached and not earned yet (EXP granted once, in the
    /// same transaction as the PlayerAchievements row). Called after quest completion, reviews and free talk.
    /// </summary>
    Task<AchievementEvaluation> EvaluateAsync(Guid playerId, CancellationToken cancellationToken);

    /// <summary>All active achievements with progress (evaluates first, so nothing reached is missing).</summary>
    Task<Result<IReadOnlyList<AchievementDto>>> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<DashboardDto>> GetDashboardAsync(Guid userId, CancellationToken cancellationToken);
}

public static class AchievementRules
{
    /// <summary>The count of <paramref name="criterion"/> in <paramref name="counts"/>.</summary>
    public static int CountFor(string criterion, PlayerCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return criterion switch
        {
            "QuestsCompleted" => counts.QuestsCompleted,
            "PlayerLevel" => counts.PlayerLevel,
            "WordsLearned" => counts.WordsLearned,
            "WordsMastered" => counts.WordsMastered,
            "ReviewsAnswered" => counts.ReviewsAnswered,
            "FreeTalksCompleted" => counts.FreeTalksCompleted,
            _ => 0,
        };
    }

    public static bool IsReached(string criterion, int target, PlayerCounts counts) => CountFor(criterion, counts) >= target;
}
