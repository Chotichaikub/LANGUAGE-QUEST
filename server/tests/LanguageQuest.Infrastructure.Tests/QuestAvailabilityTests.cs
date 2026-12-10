using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Quests;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class QuestAvailabilityTests
{
    [Theory]
    [InlineData(1, 1, QuestStatus.Available)]
    [InlineData(5, 3, QuestStatus.Available)]
    [InlineData(1, 3, QuestStatus.Locked)]
    public void Without_progress_status_depends_on_zone_level(int playerLevel, int zoneLevel, QuestStatus expected) =>
        Assert.Equal(expected, QuestAvailability.Resolve(playerLevel, zoneLevel, storedStatus: null));

    [Theory]
    [InlineData(QuestStatus.InProgress)]
    [InlineData(QuestStatus.Completed)]
    [InlineData(QuestStatus.Failed)]
    public void Stored_progress_wins_even_when_the_zone_would_be_locked(QuestStatus stored) =>
        Assert.Equal(stored, QuestAvailability.Resolve(playerLevel: 1, zoneRequiredLevel: 3, stored));
}
