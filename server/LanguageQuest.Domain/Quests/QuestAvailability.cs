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
}
