using LanguageQuest.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Persistence;

internal sealed class DatabaseConnectivity(LanguageQuestDbContext dbContext) : IDatabaseConnectivity
{
    // EF Core's CanConnectAsync returns false (instead of throwing) when the
    // server is unreachable or the database does not exist yet.
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        dbContext.Database.CanConnectAsync(cancellationToken);
}
