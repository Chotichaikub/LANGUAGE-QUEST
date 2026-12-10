using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", t =>
            t.HasCheckConstraint("CK_Users_Email_NotBlank", "LEN([Email]) > 0"));

        builder.HasKey(u => u.UserId);
        builder.Property(u => u.UserId).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(User.EmailMaxLength).IsRequired();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.PasswordHash).HasMaxLength(User.PasswordHashMaxLength).IsRequired();
        builder.Property(u => u.DisplayName).HasMaxLength(User.DisplayNameMaxLength).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.IsActive).IsRequired();
    }
}

internal sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.ToTable("Players", t =>
        {
            t.HasCheckConstraint("CK_Players_PlayerLevel", "[PlayerLevel] >= 1");
            t.HasCheckConstraint("CK_Players_TotalExp", "[TotalExp] >= 0");
            t.HasCheckConstraint("CK_Players_Coins", "[Coins] >= 0");
            t.HasCheckConstraint("CK_Players_AvatarConfig_Json", "[AvatarConfig] IS NULL OR ISJSON([AvatarConfig]) = 1");
        });

        builder.HasKey(p => p.PlayerId);
        builder.Property(p => p.PlayerId).ValueGeneratedNever();
        builder.Property(p => p.CharacterName).HasMaxLength(Player.CharacterNameMaxLength).IsRequired();
        builder.Property(p => p.AvatarConfig);
        builder.Property(p => p.CreatedAt).IsRequired();

        // Optimistic concurrency: reward grants re-read and retry if another request changed the player.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // MVP: one player per user (unique FK).
        builder.HasOne(p => p.User)
            .WithOne()
            .HasForeignKey<Player>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.UserId).IsUnique();

        builder.HasMany(p => p.Languages)
            .WithOne()
            .HasForeignKey(l => l.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Languages).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PlayerLanguageConfiguration : IEntityTypeConfiguration<PlayerLanguage>
{
    public void Configure(EntityTypeBuilder<PlayerLanguage> builder)
    {
        builder.ToTable("PlayerLanguages", t =>
        {
            t.HasCheckConstraint("CK_PlayerLanguages_CurrentLevel",
                ConfigurationHelpers.EnumCheck<CefrLevel>(nameof(PlayerLanguage.CurrentLevel)));
            t.HasCheckConstraint("CK_PlayerLanguages_LearningXp", "[LearningXp] >= 0");
        });

        builder.HasKey(l => l.PlayerLanguageId);
        builder.Property(l => l.CurrentLevel)
            .HasConversion<string>()
            .HasMaxLength(ConfigurationHelpers.EnumMaxLength)
            .IsRequired();

        builder.HasOne(l => l.Language)
            .WithMany()
            .HasForeignKey(l => l.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.PlayerId, l.LanguageId }).IsUnique();
    }
}
