using LanguageQuest.Application.Players;
using LanguageQuest.Domain.Players;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Queries;

internal sealed class PlayerQueries(LanguageQuestDbContext db) : IPlayerQueries
{
    public async Task<PlayerProfileDto?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await db.Players
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.User!.IsActive)
            .Select(p => new
            {
                p.PlayerId,
                p.UserId,
                p.User!.Email,
                p.User.DisplayName,
                p.CharacterName,
                p.AvatarConfig,
                p.PlayerLevel,
                p.TotalExp,
                p.Coins,
                Languages = p.Languages
                    .OrderBy(l => l.LanguageId)
                    .Select(l => new { l.Language!.LanguageCode, l.Language.LanguageName, l.CurrentLevel, l.LearningXp })
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return null;
        }

        return new PlayerProfileDto(
            row.PlayerId,
            row.UserId,
            row.Email,
            row.DisplayName,
            row.CharacterName,
            row.AvatarConfig,
            row.PlayerLevel,
            row.TotalExp,
            row.Coins,
            [.. row.Languages.Select(l => new PlayerLanguageDto(l.LanguageCode, l.LanguageName, l.CurrentLevel.ToString(), l.LearningXp))],
            PlayerLevels.ExpRequiredFor(row.PlayerLevel + 1));
    }
}
