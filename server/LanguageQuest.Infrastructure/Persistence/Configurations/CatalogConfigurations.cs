using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Domain.World;
using LanguageQuest.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

// Master data uses INT keys (handoff §10 Database Standards). Seed rows use fixed IDs so
// migrations are deterministic; new seed rows must take new IDs, never reuse old ones.

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("Languages");
        builder.HasKey(l => l.LanguageId);
        builder.Property(l => l.LanguageId).ValueGeneratedNever();
        builder.Property(l => l.LanguageCode).HasMaxLength(Language.CodeMaxLength).IsRequired();
        builder.HasIndex(l => l.LanguageCode).IsUnique();
        builder.Property(l => l.LanguageName).HasMaxLength(Language.NameMaxLength).IsRequired();

        builder.HasData(SeedData.Languages);
    }
}

internal sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> builder)
    {
        builder.ToTable("Zones", t =>
            t.HasCheckConstraint("CK_Zones_RequiredLevel", "[RequiredLevel] >= 1"));
        builder.HasKey(z => z.ZoneId);
        builder.Property(z => z.ZoneId).ValueGeneratedNever();
        builder.Property(z => z.ZoneCode).HasMaxLength(Zone.CodeMaxLength).IsRequired();
        builder.HasIndex(z => z.ZoneCode).IsUnique();
        builder.Property(z => z.ZoneName).HasMaxLength(Zone.NameMaxLength).IsRequired();
        builder.Property(z => z.Description).HasMaxLength(Zone.DescriptionMaxLength);

        builder.HasMany(z => z.Locations)
            .WithOne(l => l.Zone)
            .HasForeignKey(l => l.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(z => z.Locations).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasData(SeedData.Zones);
    }
}

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("Locations");
        builder.HasKey(l => l.LocationId);
        builder.Property(l => l.LocationId).ValueGeneratedNever();
        builder.Property(l => l.LocationCode).HasMaxLength(Location.CodeMaxLength).IsRequired();
        builder.HasIndex(l => l.LocationCode).IsUnique();
        builder.Property(l => l.LocationName).HasMaxLength(Location.NameMaxLength).IsRequired();
        builder.Property(l => l.AssetKey).HasMaxLength(Location.AssetKeyMaxLength).IsRequired();

        builder.HasData(SeedData.Locations);
    }
}

internal sealed class QuestConfiguration : IEntityTypeConfiguration<Quest>
{
    public void Configure(EntityTypeBuilder<Quest> builder)
    {
        builder.ToTable("Quests", t =>
        {
            t.HasCheckConstraint("CK_Quests_LevelCode", ConfigurationHelpers.EnumCheck<CefrLevel>(nameof(Quest.LevelCode)));
            t.HasCheckConstraint("CK_Quests_QuestType", ConfigurationHelpers.EnumCheck<QuestType>(nameof(Quest.QuestType)));
            t.HasCheckConstraint("CK_Quests_Rewards", "[RewardExp] >= 0 AND [RewardCoins] >= 0");
            t.HasCheckConstraint("CK_Quests_PassScore", "[PassScore] >= 0 AND [PassScore] <= 100");
            t.HasCheckConstraint("CK_Quests_EstimatedMinutes", "[EstimatedMinutes] >= 1");
            t.HasCheckConstraint("CK_Quests_ContentVersion", "[ContentVersion] >= 1");
            t.HasCheckConstraint("CK_Quests_Json", "ISJSON([ObjectivesJson]) = 1 AND ISJSON([SkillsJson]) = 1 AND ISJSON([ScenarioJson]) = 1");
        });
        builder.HasKey(q => q.QuestId);
        builder.Property(q => q.QuestId).ValueGeneratedNever();
        builder.Property(q => q.QuestCode).HasMaxLength(Quest.CodeMaxLength).IsRequired();
        builder.HasIndex(q => q.QuestCode).IsUnique();
        builder.Property(q => q.Title).HasMaxLength(Quest.TitleMaxLength).IsRequired();
        builder.Property(q => q.Description).HasMaxLength(Quest.DescriptionMaxLength);
        builder.Property(q => q.LevelCode).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(q => q.QuestType).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();

        builder.HasOne(q => q.Location).WithMany().HasForeignKey(q => q.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Language).WithMany().HasForeignKey(q => q.LanguageId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(q => q.Steps)
            .WithOne()
            .HasForeignKey(s => s.QuestId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(q => q.Steps).UsePropertyAccessMode(PropertyAccessMode.Field);

        // GET /quests filters by language and level.
        builder.HasIndex(q => new { q.LanguageId, q.LevelCode });

        // MVP2 (M2.1) quest contract. Quests and steps are no longer seed data: content/<lang>/quests/*.json is the
        // source of truth, written by ContentImporter (rows created by earlier migrations are kept and renamed).
        builder.Property(q => q.LegacyCode).HasMaxLength(Quest.LegacyCodeMaxLength);
        builder.HasIndex(q => q.LegacyCode).IsUnique().HasFilter("[LegacyCode] IS NOT NULL");
        builder.Property(q => q.ObjectivesJson).IsRequired().HasDefaultValue("[]");
        builder.Property(q => q.SkillsJson).IsRequired().HasDefaultValue("[]");
        builder.Property(q => q.ScenarioJson).IsRequired().HasDefaultValue("{}");
        builder.Property(q => q.EstimatedMinutes).HasDefaultValue(5);
        builder.Property(q => q.PassScore).HasDefaultValue(70);
        builder.Property(q => q.IsCheckpoint).HasDefaultValue(false);
        builder.Property(q => q.ContentVersion).HasDefaultValue(1);
        builder.Property(q => q.ContentHash).HasMaxLength(64);
    }
}

internal sealed class QuestStepConfiguration : IEntityTypeConfiguration<QuestStep>
{
    public void Configure(EntityTypeBuilder<QuestStep> builder)
    {
        builder.ToTable("QuestSteps", t =>
        {
            t.HasCheckConstraint("CK_QuestSteps_StepOrder", "[StepOrder] >= 1");
            t.HasCheckConstraint("CK_QuestSteps_StepType", ConfigurationHelpers.EnumCheck<QuestStepType>(nameof(QuestStep.StepType)));
            t.HasCheckConstraint("CK_QuestSteps_ContentJson", "ISJSON([ContentJson]) = 1");
        });
        builder.HasKey(s => s.QuestStepId);
        builder.Property(s => s.QuestStepId).ValueGeneratedNever();
        builder.Property(s => s.StepType).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(s => s.Instruction).HasMaxLength(QuestStep.InstructionMaxLength).IsRequired();
        builder.Property(s => s.ContentJson).IsRequired();
        builder.HasIndex(s => new { s.QuestId, s.StepOrder }).IsUnique();
        builder.Property(s => s.StepKey).HasMaxLength(QuestStep.StepKeyMaxLength).IsRequired().HasDefaultValue("");
        builder.HasIndex(s => new { s.QuestId, s.StepKey }).IsUnique().HasFilter("[StepKey] <> ''");
    }
}

internal sealed class PlayerQuestConfiguration : IEntityTypeConfiguration<PlayerQuest>
{
    public void Configure(EntityTypeBuilder<PlayerQuest> builder)
    {
        builder.ToTable("PlayerQuests", t =>
        {
            t.HasCheckConstraint("CK_PlayerQuests_Status", ConfigurationHelpers.EnumCheck<QuestStatus>(nameof(PlayerQuest.Status)));
            t.HasCheckConstraint("CK_PlayerQuests_Score", "[Score] IS NULL OR ([Score] >= 0 AND [Score] <= 100)");
            t.HasCheckConstraint("CK_PlayerQuests_CurrentStepOrder", "[CurrentStepOrder] >= 1");
            t.HasCheckConstraint("CK_PlayerQuests_MistakeCount", "[MistakeCount] >= 0");
        });
        builder.HasKey(pq => pq.PlayerQuestId);
        builder.Property(pq => pq.CurrentStepOrder).HasDefaultValue(1);
        builder.Property(pq => pq.MistakeCount).HasDefaultValue(0);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Property(pq => pq.Status).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();

        builder.HasOne<Domain.Players.Player>()
            .WithMany()
            .HasForeignKey(pq => pq.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(pq => pq.Quest)
            .WithMany()
            .HasForeignKey(pq => pq.QuestId)
            .OnDelete(DeleteBehavior.Restrict);

        // One progress row per player and quest: the base for idempotent completion in Phase 5.
        builder.HasIndex(pq => new { pq.PlayerId, pq.QuestId }).IsUnique();
    }
}

internal sealed class RewardTransactionConfiguration : IEntityTypeConfiguration<RewardTransaction>
{
    public void Configure(EntityTypeBuilder<RewardTransaction> builder)
    {
        builder.ToTable("RewardTransactions", t =>
            t.HasCheckConstraint("CK_RewardTransactions_Amounts", "[Exp] >= 0 AND [Coins] >= 0"));
        builder.HasKey(r => r.RewardTransactionId);
        builder.Property(r => r.Source).HasMaxLength(RewardTransaction.SourceMaxLength).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();

        builder.HasOne<Domain.Players.Player>().WithMany().HasForeignKey(r => r.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Quest>().WithMany().HasForeignKey(r => r.QuestId).OnDelete(DeleteBehavior.Restrict);

        // The idempotency guarantee: one reward per player, quest and source — enforced by SQL Server.
        builder.HasIndex(r => new { r.PlayerId, r.QuestId, r.Source }).IsUnique();
    }
}

internal sealed class QuestPrerequisiteConfiguration : IEntityTypeConfiguration<QuestPrerequisite>
{
    public void Configure(EntityTypeBuilder<QuestPrerequisite> builder)
    {
        builder.ToTable("QuestPrerequisites", t => t.HasCheckConstraint("CK_QuestPrerequisites_NotSelf", "[QuestId] <> [RequiredQuestId]"));
        builder.HasKey(p => new { p.QuestId, p.RequiredQuestId });
        builder.HasOne<Quest>().WithMany().HasForeignKey(p => p.QuestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Quest>().WithMany().HasForeignKey(p => p.RequiredQuestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.RequiredQuestId);
    }
}

internal sealed class PlayerQuestStepConfiguration : IEntityTypeConfiguration<PlayerQuestStep>
{
    public void Configure(EntityTypeBuilder<PlayerQuestStep> builder)
    {
        builder.ToTable("PlayerQuestSteps", t =>
        {
            t.HasCheckConstraint("CK_PlayerQuestSteps_BestScore", "[BestScore] >= 0 AND [BestScore] <= 100");
            t.HasCheckConstraint("CK_PlayerQuestSteps_Attempts", "[Attempts] >= 0");
            t.HasCheckConstraint("CK_PlayerQuestSteps_StepOrder", "[StepOrder] >= 1");
            t.HasCheckConstraint("CK_PlayerQuestSteps_DimensionsJson", "ISJSON([DimensionsJson]) = 1");
            t.HasCheckConstraint("CK_PlayerQuestSteps_FirstDimensionsJson", "ISJSON([FirstDimensionsJson]) = 1");
            t.HasCheckConstraint("CK_PlayerQuestSteps_FirstScore", "[FirstScore] IS NULL OR ([FirstScore] >= 0 AND [FirstScore] <= 100)");
        });
        builder.HasKey(s => s.PlayerQuestStepId);
        builder.Property(s => s.DimensionsJson).IsRequired();
        builder.Property(s => s.FirstDimensionsJson).IsRequired().HasDefaultValue("{}");
        builder.HasOne<PlayerQuest>().WithMany().HasForeignKey(s => s.PlayerQuestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.PlayerQuestId, s.StepOrder }).IsUnique();
    }
}

/// <summary>MVP2 M2.3: one row per finished try of a quest (auditable assessment). Kept when the quest is retried.</summary>
internal sealed class QuestAttemptConfiguration : IEntityTypeConfiguration<QuestAttempt>
{
    public void Configure(EntityTypeBuilder<QuestAttempt> builder)
    {
        builder.ToTable("QuestAttempts", t =>
        {
            t.HasCheckConstraint("CK_QuestAttempts_Score", "[Score] >= 0 AND [Score] <= 100");
            t.HasCheckConstraint("CK_QuestAttempts_PassScore", "[PassScore] >= 0 AND [PassScore] <= 100");
            t.HasCheckConstraint("CK_QuestAttempts_AttemptNumber", "[AttemptNumber] >= 1");
            t.HasCheckConstraint("CK_QuestAttempts_DimensionsJson", "ISJSON([DimensionsJson]) = 1");
        });
        builder.HasKey(a => a.QuestAttemptId);
        builder.Property(a => a.DimensionsJson).IsRequired();
        builder.HasOne<PlayerQuest>().WithMany().HasForeignKey(a => a.PlayerQuestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => new { a.PlayerQuestId, a.AttemptNumber }).IsUnique(); // a retried "complete" cannot add a second row
        builder.HasIndex(a => new { a.PlayerId, a.FinishedAt });
    }
}
