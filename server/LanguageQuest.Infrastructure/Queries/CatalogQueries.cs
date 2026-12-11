using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Common;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Queries;

internal sealed class CatalogQueries(LanguageQuestDbContext db) : ICatalogQueries
{
    public async Task<IReadOnlyList<LanguageDto>> GetLanguagesAsync(CancellationToken cancellationToken) =>
        await db.Languages
            .AsNoTracking()
            .OrderByDescending(l => l.IsActive)
            .ThenBy(l => l.LanguageId)
            .Select(l => new LanguageDto(l.LanguageCode, l.LanguageName, l.IsActive))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ZoneDto>> GetZonesAsync(CancellationToken cancellationToken)
    {
        var zones = await db.Zones
            .AsNoTracking()
            .Where(z => z.IsActive)
            .OrderBy(z => z.SortOrder)
            .Select(z => new
            {
                z.ZoneCode,
                z.ZoneName,
                z.Description,
                z.RequiredLevel,
                Locations = z.Locations
                    .Where(l => l.IsActive)
                    .OrderBy(l => l.SortOrder)
                    .Select(l => new LocationDto(l.LocationCode, l.LocationName, l.AssetKey))
                    .ToList(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. zones.Select(z => new ZoneDto(z.ZoneCode, z.ZoneName, z.Description, z.RequiredLevel, z.Locations))];
    }

    public async Task<Result<IReadOnlyList<QuestSummaryDto>>> GetQuestsForUserAsync(
        Guid userId, QuestFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var errors = new Dictionary<string, string[]>();
        var languageCode = string.IsNullOrWhiteSpace(filter.LanguageCode)
            ? Language.English
            : filter.LanguageCode.Trim().ToLowerInvariant();
        var zoneCode = string.IsNullOrWhiteSpace(filter.ZoneCode) ? null : filter.ZoneCode.Trim().ToUpperInvariant();

        CefrLevel? level = null;
        if (!string.IsNullOrWhiteSpace(filter.LevelCode))
        {
            if (Enum.TryParse<CefrLevel>(filter.LevelCode.Trim(), ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed)
                && !int.TryParse(filter.LevelCode, out _))
            {
                level = parsed;
            }
            else
            {
                errors["levelCode"] = [$"levelCode must be one of: {string.Join(", ", Enum.GetNames<CefrLevel>())}."];
            }
        }

        var languageActive = await db.Languages
            .AsNoTracking()
            .Where(l => l.LanguageCode == languageCode)
            .Select(l => (bool?)l.IsActive)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (languageActive is not true)
        {
            errors["languageCode"] = [languageActive is null
                ? $"Unknown language '{languageCode}'."
                : $"Language '{languageCode}' is not available yet."];
        }

        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        var player = await db.Players
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => new { p.PlayerId, p.PlayerLevel })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (player is null)
        {
            return new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account.");
        }

        var query = db.Quests
            .AsNoTracking()
            .Where(q => q.IsActive
                        && q.Language!.LanguageCode == languageCode
                        && q.Location!.IsActive
                        && q.Location.Zone!.IsActive);
        if (zoneCode is not null)
        {
            query = query.Where(q => q.Location!.Zone!.ZoneCode == zoneCode);
        }

        if (level is { } lv)
        {
            query = query.Where(q => q.LevelCode == lv);
        }

        var rows = await query
            .OrderBy(q => q.Location!.Zone!.SortOrder)
            .ThenBy(q => q.SortOrder)
            .ThenBy(q => q.LevelCode)
            .ThenBy(q => q.QuestCode) // deterministic even if two quests share a sort order
            .Select(q => new
            {
                q.QuestId,
                q.QuestCode,
                q.Title,
                q.Description,
                q.LevelCode,
                q.QuestType,
                q.RewardExp,
                q.RewardCoins,
                ZoneCode = q.Location!.Zone!.ZoneCode,
                ZoneRequiredLevel = q.Location.Zone.RequiredLevel,
                q.Location.LocationCode,
                StoredStatus = db.PlayerQuests
                    .Where(pq => pq.PlayerId == player.PlayerId && pq.QuestId == q.QuestId)
                    .Select(pq => (QuestStatus?)pq.Status)
                    .FirstOrDefault(),
                Prerequisites = db.QuestPrerequisites.Count(p => p.QuestId == q.QuestId),
                PrerequisitesDone = db.QuestPrerequisites.Count(p => p.QuestId == q.QuestId
                    && db.PlayerQuests.Any(pq => pq.PlayerId == player.PlayerId && pq.QuestId == p.RequiredQuestId && pq.Status == QuestStatus.Completed)),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<QuestSummaryDto> result =
        [
            .. rows.Select(r => new QuestSummaryDto(
                r.QuestId,
                r.QuestCode,
                r.Title,
                r.Description,
                languageCode,
                r.LevelCode.ToString(),
                r.QuestType.ToString(),
                r.ZoneCode,
                r.LocationCode,
                r.RewardExp,
                r.RewardCoins,
                QuestAvailability.Resolve(player.PlayerLevel, r.ZoneRequiredLevel, r.StoredStatus, r.Prerequisites, r.PrerequisitesDone).ToString())),
        ];
        return Result<IReadOnlyList<QuestSummaryDto>>.Success(result);
    }
}
