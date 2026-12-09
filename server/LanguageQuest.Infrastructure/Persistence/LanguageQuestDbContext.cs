using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Persistence;

/// <summary>
/// EF Core Code First context. Phase 1 has no entities yet; Phase 2 adds the
/// Core tables (Users, Players, Languages, Zones, Locations, Quests, ...).
/// Entity configurations live in <c>Persistence/Configurations</c> and are picked up automatically.
/// </summary>
public sealed class LanguageQuestDbContext(DbContextOptions<LanguageQuestDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LanguageQuestDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
