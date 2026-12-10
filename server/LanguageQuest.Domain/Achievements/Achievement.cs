namespace LanguageQuest.Domain.Achievements;

/// <summary>What an achievement counts (Phase 8). The target is data (<see cref="Achievement.Target"/>).</summary>
public enum AchievementCriterion
{
    QuestsCompleted = 1,
    PlayerLevel = 2,
    WordsLearned = 3,
    WordsMastered = 4,
    ReviewsAnswered = 5,
    FreeTalksCompleted = 6,
}

/// <summary>Master data (handoff §10 Achievements): reached when the criterion's count is at least the target.</summary>
public sealed class Achievement
{
    public const int CodeMaxLength = 30;
    public const int NameMaxLength = 60;
    public const int DescriptionMaxLength = 200;

    private Achievement()
    {
    }

    public int AchievementId { get; private set; }

    /// <summary>Stable business key, e.g. FIRST_QUEST. Unique.</summary>
    public string AchievementCode { get; private set; } = string.Empty;

    public string AchievementName { get; private set; } = string.Empty;

    public string NameTh { get; private set; } = string.Empty;

    public string DescriptionTh { get; private set; } = string.Empty;

    public AchievementCriterion Criterion { get; private set; }

    public int Target { get; private set; }

    public int RewardExp { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }
}

/// <summary>
/// An achievement a player earned (handoff §10 PlayerAchievements). Unique per (player, achievement), so the
/// reward can be granted only once; <see cref="RewardExp"/> keeps what was actually granted (the ledger).
/// </summary>
public sealed class PlayerAchievement
{
    private PlayerAchievement()
    {
    }

    public long PlayerAchievementId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int AchievementId { get; private set; }

    public int RewardExp { get; private set; }

    public DateTime EarnedAt { get; private set; }

    public static PlayerAchievement Earn(Guid playerId, int achievementId, int rewardExp, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rewardExp);
        return new PlayerAchievement { PlayerId = playerId, AchievementId = achievementId, RewardExp = rewardExp, EarnedAt = nowUtc };
    }
}
