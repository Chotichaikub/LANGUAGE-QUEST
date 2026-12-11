using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Npcs;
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

    public DbSet<RewardTransaction> RewardTransactions => Set<RewardTransaction>();

    public DbSet<Npc> Npcs => Set<Npc>();

    public DbSet<Dialogue> Dialogues => Set<Dialogue>();

    public DbSet<Vocabulary> VocabularyEntries => Set<Vocabulary>();

    public DbSet<PlayerVocabulary> PlayerVocabularies => Set<PlayerVocabulary>();

    public DbSet<PlayerMistake> PlayerMistakes => Set<PlayerMistake>();

    public DbSet<PlayerProgress> PlayerProgressRecords => Set<PlayerProgress>();

    public DbSet<Domain.Ai.AiUsage> AiUsages => Set<Domain.Ai.AiUsage>();

    public DbSet<Domain.Ai.AiConversation> AiConversations => Set<Domain.Ai.AiConversation>();

    public DbSet<QuestPrerequisite> QuestPrerequisites => Set<QuestPrerequisite>();

    public DbSet<PlayerQuestStep> PlayerQuestSteps => Set<PlayerQuestStep>();

    public DbSet<QuestAttempt> QuestAttempts => Set<QuestAttempt>();

    public DbSet<Domain.Achievements.Achievement> Achievements => Set<Domain.Achievements.Achievement>();

    public DbSet<Domain.Achievements.PlayerAchievement> PlayerAchievements => Set<Domain.Achievements.PlayerAchievement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LanguageQuestDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
