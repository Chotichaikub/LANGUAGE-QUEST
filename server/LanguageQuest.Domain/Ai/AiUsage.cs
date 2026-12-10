namespace LanguageQuest.Domain.Ai;

/// <summary>
/// Per-player, per-day (UTC) usage of the AI gateway (Phase 7). Used to enforce daily quotas so a paid
/// provider can never run up an unbounded bill. One row per (PlayerId, UsageDate).
/// </summary>
public sealed class AiUsage
{
    private AiUsage()
    {
    }

    public long AiUsageId { get; private set; }

    public Guid PlayerId { get; private set; }

    public DateOnly UsageDate { get; private set; }

    /// <summary>Free-talk messages answered (scripted or AI).</summary>
    public int ChatMessages { get; private set; }

    /// <summary>Free-talk conversations the player finished by answering to the end (Phase 8 achievements).</summary>
    public int FreeTalksCompleted { get; private set; }

    public int SpeechToTextRequests { get; private set; }

    public int TextToSpeechCharacters { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static AiUsage Start(Guid playerId, DateOnly usageDate, DateTime nowUtc) =>
        new() { PlayerId = playerId, UsageDate = usageDate, UpdatedAt = nowUtc };

    public void AddChatMessage(DateTime nowUtc)
    {
        ChatMessages++;
        UpdatedAt = nowUtc;
    }

    public void AddFreeTalkCompleted(DateTime nowUtc)
    {
        FreeTalksCompleted++;
        UpdatedAt = nowUtc;
    }

    public void AddSpeechToText(DateTime nowUtc)
    {
        SpeechToTextRequests++;
        UpdatedAt = nowUtc;
    }

    public void AddTextToSpeech(int characters, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characters);
        TextToSpeechCharacters += characters;
        UpdatedAt = nowUtc;
    }
}
