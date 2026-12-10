using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Npcs;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

internal sealed class NpcConfiguration : IEntityTypeConfiguration<Npc>
{
    public void Configure(EntityTypeBuilder<Npc> builder)
    {
        builder.ToTable("Npcs", t =>
            t.HasCheckConstraint("CK_Npcs_Role", ConfigurationHelpers.EnumCheck<NpcRole>(nameof(Npc.Role))));
        builder.HasKey(n => n.NpcId);
        builder.Property(n => n.NpcId).ValueGeneratedNever();
        builder.Property(n => n.NpcCode).HasMaxLength(Npc.CodeMaxLength).IsRequired();
        builder.HasIndex(n => n.NpcCode).IsUnique();
        builder.Property(n => n.DisplayName).HasMaxLength(Npc.NameMaxLength).IsRequired();
        builder.Property(n => n.Role).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();

        builder.HasOne(n => n.Location).WithMany().HasForeignKey(n => n.LocationId).OnDelete(DeleteBehavior.Restrict);

        // GET /npcs?locationCode=... lists the NPCs of one location.
        builder.HasIndex(n => new { n.LocationId, n.SortOrder });

        builder.HasData(SeedData.Npcs);
    }
}

internal sealed class DialogueConfiguration : IEntityTypeConfiguration<Dialogue>
{
    public void Configure(EntityTypeBuilder<Dialogue> builder)
    {
        builder.ToTable("Dialogues", t =>
        {
            t.HasCheckConstraint("CK_Dialogues_LevelCode", ConfigurationHelpers.EnumCheck<CefrLevel>(nameof(Dialogue.LevelCode)));
            t.HasCheckConstraint("CK_Dialogues_Mode", ConfigurationHelpers.EnumCheck<ConversationMode>(nameof(Dialogue.Mode)));
            t.HasCheckConstraint("CK_Dialogues_ContentJson", "ISJSON([ContentJson]) = 1");
        });
        builder.HasKey(d => d.DialogueId);
        builder.Property(d => d.DialogueId).ValueGeneratedNever();
        builder.Property(d => d.DialogueCode).HasMaxLength(Dialogue.CodeMaxLength).IsRequired();
        builder.HasIndex(d => d.DialogueCode).IsUnique();
        builder.Property(d => d.Title).HasMaxLength(Dialogue.TitleMaxLength).IsRequired();
        builder.Property(d => d.LevelCode).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(d => d.Mode).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(d => d.ContentJson).IsRequired();

        builder.HasOne(d => d.Npc).WithMany().HasForeignKey(d => d.NpcId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Language>().WithMany().HasForeignKey(d => d.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quest>().WithMany().HasForeignKey(d => d.QuestId).OnDelete(DeleteBehavior.Restrict);

        // Default dialogue lookup: by NPC + language, ordered.
        builder.HasIndex(d => new { d.NpcId, d.LanguageId, d.SortOrder });

        builder.HasData(SeedData.Dialogues);
    }
}
