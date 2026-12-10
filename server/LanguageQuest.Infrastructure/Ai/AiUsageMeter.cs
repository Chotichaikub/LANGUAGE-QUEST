using LanguageQuest.Domain.Ai;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>Loads (or starts) today's <see cref="AiUsage"/> row of a player. Days are UTC.</summary>
internal static class AiUsageMeter
{
    public static async Task<AiUsage> TodayAsync(LanguageQuestDbContext db, Guid playerId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        var usage = await db.AiUsages
            .FirstOrDefaultAsync(u => u.PlayerId == playerId && u.UsageDate == today, cancellationToken)
            .ConfigureAwait(false);
        if (usage is null)
        {
            usage = AiUsage.Start(playerId, today, nowUtc);
            db.AiUsages.Add(usage);
        }

        return usage;
    }

    public static async Task<Guid?> PlayerIdAsync(LanguageQuestDbContext db, Guid userId, CancellationToken cancellationToken) =>
        await db.Players.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => (Guid?)p.PlayerId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
}
