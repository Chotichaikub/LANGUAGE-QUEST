using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

// Handoff §10 Phase B tables (+ PlayerMistakes, agreed in Phase 6). Event tables use BIGINT keys (§10 standards).

internal sealed class VocabularyConfiguration : IEntityTypeConfiguration<Vocabulary>
{
    public void Configure(EntityTypeBuilder<Vocabulary> builder)
    {
        builder.ToTable("Vocabulary", t =>
            t.HasCheckConstraint("CK_Vocabulary_LevelCode", ConfigurationHelpers.EnumCheck<CefrLevel>(nameof(Vocabulary.LevelCode))));
        builder.HasKey(v => v.VocabularyId);
        builder.Property(v => v.VocabularyId).ValueGeneratedNever();
        builder.Property(v => v.Word).HasMaxLength(Vocabulary.WordMaxLength).IsRequired();
        builder.Property(v => v.Pronunciation).HasMaxLength(Vocabulary.PronunciationMaxLength);
        builder.Property(v => v.MeaningTh).HasMaxLength(Vocabulary.MeaningMaxLength).IsRequired();
        builder.Property(v => v.ExampleSentence).HasMaxLength(Vocabulary.ExampleMaxLength);
        builder.Property(v => v.AudioUrl).HasMaxLength(Vocabulary.AudioUrlMaxLength);
        builder.Property(v => v.Category).HasMaxLength(Vocabulary.CategoryMaxLength).IsRequired();
        builder.Property(v => v.LevelCode).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.HasOne<Language>().WithMany().HasForeignKey(v => v.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.LanguageId, v.Word }).IsUnique();
        builder.HasIndex(v => new { v.LanguageId, v.LevelCode, v.Category });

        builder.HasData(SeedData.Vocabulary);
    }
}

internal sealed class PlayerVocabularyConfiguration : IEntityTypeConfiguration<PlayerVocabulary>
{
    public void Configure(EntityTypeBuilder<PlayerVocabulary> builder)
    {
        builder.ToTable("PlayerVocabulary", t =>
        {
            t.HasCheckConstraint("CK_PlayerVocabulary_Box", $"[Box] BETWEEN {SpacedRepetition.FirstBox} AND {SpacedRepetition.LastBox}");
            t.HasCheckConstraint("CK_PlayerVocabulary_Mastery", "[MasteryScore] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_PlayerVocabulary_Counts", "[CorrectCount] >= 0 AND [IncorrectCount] >= 0");
        });
        builder.HasKey(pv => pv.PlayerVocabularyId);
        builder.HasOne<Player>().WithMany().HasForeignKey(pv => pv.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(pv => pv.Vocabulary).WithMany().HasForeignKey(pv => pv.VocabularyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pv => new { pv.PlayerId, pv.VocabularyId }).IsUnique();
        builder.HasIndex(pv => new { pv.PlayerId, pv.NextReviewAt }); // review queue
    }
}

internal sealed class PlayerMistakeConfiguration : IEntityTypeConfiguration<PlayerMistake>
{
    public void Configure(EntityTypeBuilder<PlayerMistake> builder)
    {
        builder.ToTable("PlayerMistakes", t =>
        {
            t.HasCheckConstraint("CK_PlayerMistakes_MistakeType", ConfigurationHelpers.EnumCheck<MistakeType>(nameof(PlayerMistake.MistakeType)));
            t.HasCheckConstraint("CK_PlayerMistakes_SkillType", ConfigurationHelpers.EnumCheck<SkillType>(nameof(PlayerMistake.SkillType)));
            t.HasCheckConstraint("CK_PlayerMistakes_Source", ConfigurationHelpers.EnumCheck<LearningSource>(nameof(PlayerMistake.Source)));
        });
        builder.HasKey(m => m.PlayerMistakeId);
        builder.Property(m => m.MistakeType).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(m => m.SkillType).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(m => m.Source).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(m => m.Answer).HasMaxLength(PlayerMistake.AnswerMaxLength);
        builder.HasOne<Player>().WithMany().HasForeignKey(m => m.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Quest>().WithMany().HasForeignKey(m => m.QuestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Vocabulary>().WithMany().HasForeignKey(m => m.VocabularyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.PlayerId, m.CreatedAt });
    }
}

internal sealed class PlayerProgressConfiguration : IEntityTypeConfiguration<PlayerProgress>
{
    public void Configure(EntityTypeBuilder<PlayerProgress> builder)
    {
        builder.ToTable("PlayerProgress", t =>
        {
            t.HasCheckConstraint("CK_PlayerProgress_Score", "[Score] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_PlayerProgress_SkillType", ConfigurationHelpers.EnumCheck<SkillType>(nameof(PlayerProgress.SkillType)));
            t.HasCheckConstraint("CK_PlayerProgress_Source", ConfigurationHelpers.EnumCheck<LearningSource>(nameof(PlayerProgress.Source)));
        });
        builder.HasKey(p => p.ProgressId);
        builder.Property(p => p.SkillType).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(p => p.Source).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.HasOne<Player>().WithMany().HasForeignKey(p => p.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Language>().WithMany().HasForeignKey(p => p.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.PlayerId, p.SkillType, p.RecordedAt }); // last N per skill
    }
}
