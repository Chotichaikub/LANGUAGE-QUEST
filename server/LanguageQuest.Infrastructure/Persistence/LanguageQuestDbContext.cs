using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Domain.Users;
using LanguageQuest.Domain.World;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Persistence;

/// <summary>
/// EF Core Code First context. Entity configurations (keys, constraints, indexes, seed data)
/// live in <c>Persistence/Configurations</c> and are picked up automatically.
/// </summary>
public sealed class LanguageQuestDbContext(DbContextOptions<LanguageQuestDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Player> Players => Set<Player>();

    public DbSet<PlayerLanguage> PlayerLanguages => Set<PlayerLanguage>();

    public DbSet<Language> Languages => Set<Language>();

    public DbSet<Zone> Zones => Set<Zone>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<Quest> Quests => Set<Quest>();

    public DbSet<QuestStep> QuestSteps => Set<QuestStep>();

    public DbSet<PlayerQuest> PlayerQuests => Set<PlayerQuest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LanguageQuestDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
