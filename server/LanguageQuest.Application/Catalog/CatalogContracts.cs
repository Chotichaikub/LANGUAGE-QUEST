using LanguageQuest.Application.Common;

namespace LanguageQuest.Application.Catalog;

public sealed record LanguageDto(string LanguageCode, string LanguageName, bool IsActive);

public sealed record LocationDto(string LocationCode, string LocationName, string AssetKey);

public sealed record ZoneDto(
    string ZoneCode,
    string ZoneName,
    string? Description,
    int RequiredLevel,
    IReadOnlyList<LocationDto> Locations);

/// <param name="Status">Locked | Available | InProgress | Completed | Failed (for the calling player).</param>
public sealed record QuestSummaryDto(
    int QuestId,
    string QuestCode,
    string Title,
    string? Description,
    string LanguageCode,
    string LevelCode,
    string QuestType,
    string ZoneCode,
    string LocationCode,
    int RewardExp,
    int RewardCoins,
    string Status);

/// <summary>Query string of GET /api/v1/quests. All optional; language defaults to English.</summary>
public sealed record QuestFilter(string? LanguageCode, string? ZoneCode, string? LevelCode);

public interface ICatalogQueries
{
    /// <summary>All languages, active ones first (inactive = planned, e.g. Japanese/Korean).</summary>
    Task<IReadOnlyList<LanguageDto>> GetLanguagesAsync(CancellationToken cancellationToken);

    /// <summary>Active zones with their active locations, in world order.</summary>
    Task<IReadOnlyList<ZoneDto>> GetZonesAsync(CancellationToken cancellationToken);

    /// <summary>Active quests with the calling player's status. Fails with Validation for bad filters, NotFound without a player.</summary>
    Task<Result<IReadOnlyList<QuestSummaryDto>>> GetQuestsForUserAsync(
        Guid userId, QuestFilter filter, CancellationToken cancellationToken);
}
