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
