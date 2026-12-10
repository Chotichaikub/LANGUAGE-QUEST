using LanguageQuest.Domain.Achievements;
using LanguageQuest.Domain.Players;
using LanguageQuest.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

// Handoff §10 Achievements / PlayerAchievements (+ NameTh, Criterion, Target: data-driven rules).

internal sealed class AchievementConfiguration : IEntityTypeConfiguration<Achievement>
{
    public void Configure(EntityTypeBuilder<Achievement> builder)
    {
        builder.ToTable("Achievements", t =>
        {
            t.HasCheckConstraint("CK_Achievements_Criterion", ConfigurationHelpers.EnumCheck<AchievementCriterion>(nameof(Achievement.Criterion)));
            t.HasCheckConstraint("CK_Achievements_Target", "[Target] >= 1");
            t.HasCheckConstraint("CK_Achievements_RewardExp", "[RewardExp] >= 0");
        });
        builder.HasKey(a => a.AchievementId);
        builder.Property(a => a.AchievementId).ValueGeneratedNever();
        builder.Property(a => a.AchievementCode).HasMaxLength(Achievement.CodeMaxLength).IsRequired();
        builder.Property(a => a.AchievementName).HasMaxLength(Achievement.NameMaxLength).IsRequired();
        builder.Property(a => a.NameTh).HasMaxLength(Achievement.NameMaxLength).IsRequired();
        builder.Property(a => a.DescriptionTh).HasMaxLength(Achievement.DescriptionMaxLength).IsRequired();
        builder.Property(a => a.Criterion).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.HasIndex(a => a.AchievementCode).IsUnique();

        builder.HasData(SeedData.Achievements);
    }
}

internal sealed class PlayerAchievementConfiguration : IEntityTypeConfiguration<PlayerAchievement>
{
    public void Configure(EntityTypeBuilder<PlayerAchievement> builder)
    {
        builder.ToTable("PlayerAchievements", t => t.HasCheckConstraint("CK_PlayerAchievements_RewardExp", "[RewardExp] >= 0"));
        builder.HasKey(pa => pa.PlayerAchievementId);
        builder.HasOne<Player>().WithMany().HasForeignKey(pa => pa.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Achievement>().WithMany().HasForeignKey(pa => pa.AchievementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pa => new { pa.PlayerId, pa.AchievementId }).IsUnique(); // the reward can be granted only once
    }
}
