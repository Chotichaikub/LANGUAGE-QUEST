using LanguageQuest.Domain.Common;

namespace LanguageQuest.Domain.Quests;

/// <summary>
/// Phase 2 rule for the status a player sees on a quest:
/// a stored <see cref="PlayerQuest"/> status wins; otherwise the quest is
/// <see cref="QuestStatus.Locked"/> while the player's level is below the zone's required level,
/// and <see cref="QuestStatus.Available"/> after that.
/// Prerequisite chains between quests come with the quest engine (Phase 5).
/// </summary>
public static class QuestAvailability
{
    public static QuestStatus Resolve(int playerLevel, int zoneRequiredLevel, QuestStatus? storedStatus)
    {
        if (storedStatus is { } status)
        {
            return status;
        }

        return playerLevel >= zoneRequiredLevel ? QuestStatus.Available : QuestStatus.Locked;
    }

    /// <summary>
    /// MVP2: a quest with prerequisites is available exactly when all of them are completed (the zone level
    /// is not used then); a quest without prerequisites keeps the zone-level rule. Stored progress always wins.
    /// </summary>
    public static QuestStatus Resolve(int playerLevel, int zoneRequiredLevel, QuestStatus? storedStatus, int prerequisiteCount, int prerequisitesCompleted)
    {
        if (storedStatus is { } status) return status;
        if (prerequisiteCount > 0) return prerequisitesCompleted >= prerequisiteCount ? QuestStatus.Available : QuestStatus.Locked;
        return Resolve(playerLevel, zoneRequiredLevel, null);
    }
}
