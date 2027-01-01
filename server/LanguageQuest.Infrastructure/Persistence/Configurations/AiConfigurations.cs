using LanguageQuest.Domain.Ai;
using LanguageQuest.Domain.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageQuest.Infrastructure.Persistence.Configurations;

internal sealed class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
{
    public void Configure(EntityTypeBuilder<AiUsage> builder)
    {
        builder.ToTable("AiUsage", t =>
        {
            t.HasCheckConstraint("CK_AiUsage_ChatMessages", "[ChatMessages] >= 0");
            t.HasCheckConstraint("CK_AiUsage_FreeTalksCompleted", "[FreeTalksCompleted] >= 0");
            t.HasCheckConstraint("CK_AiUsage_SpeechToTextRequests", "[SpeechToTextRequests] >= 0");
            t.HasCheckConstraint("CK_AiUsage_TextToSpeechCharacters", "[TextToSpeechCharacters] >= 0");
        });
        builder.HasKey(u => u.AiUsageId);
        builder.HasOne<Player>().WithMany().HasForeignKey(u => u.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(u => new { u.PlayerId, u.UsageDate }).IsUnique();
    }
}

internal sealed class AiConversationConfiguration : IEntityTypeConfiguration<AiConversation>
{
    public void Configure(EntityTypeBuilder<AiConversation> builder)
    {
        builder.ToTable("AiConversations", t =>
        {
            t.HasCheckConstraint("CK_AiConversations_Status", ConfigurationHelpers.EnumCheck<ConversationStatus>(nameof(AiConversation.Status)));
            t.HasCheckConstraint("CK_AiConversations_Turns", "[TurnCount] >= 1 AND [TurnIndex] >= 0 AND [TurnIndex] <= [TurnCount]");
            t.HasCheckConstraint("CK_AiConversations_Counts", "[TurnTries] >= 0 AND [MessageCount] >= 0");
        });
        builder.HasKey(c => c.AiConversationId);
        builder.Property(c => c.AiConversationId).ValueGeneratedNever();
        builder.Property(c => c.Mode).HasMaxLength(10).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(ConfigurationHelpers.EnumMaxLength).IsRequired();
        builder.Property(c => c.ResultsJson).IsRequired();
        builder.Property(c => c.LastClientMessageId).HasMaxLength(AiConversation.MaxClientMessageIdLength);
        builder.Property(c => c.MessageCount).IsConcurrencyToken();
        builder.HasOne<Player>().WithMany().HasForeignKey(c => c.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Domain.Quests.PlayerQuest>().WithMany().HasForeignKey(c => c.PlayerQuestId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(c => new { c.PlayerQuestId, c.StepOrder, c.Status });
    }
}
