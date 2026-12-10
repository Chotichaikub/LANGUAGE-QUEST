namespace LanguageQuest.Application.Ai;

/// <summary>
/// Configuration section "Ai" (Phase 7). Providers are chosen by name; "Offline" needs no key and no network.
/// API keys of real providers are read only on the server, from User Secrets or environment variables
/// (e.g. Ai:Providers:&lt;Name&gt;:ApiKey / Ai__Providers__&lt;Name&gt;__ApiKey), never from appsettings or Unity.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";
    public const string Offline = "Offline";

    public string ChatProvider { get; set; } = Offline;

    public string SpeechToTextProvider { get; set; } = Offline;

    public string TextToSpeechProvider { get; set; } = Offline;

    /// <summary>Free-talk messages per player per UTC day.</summary>
    public int DailyChatLimit { get; set; } = 200;

    public int DailySpeechToTextLimit { get; set; } = 100;

    public int DailyTextToSpeechCharacters { get; set; } = 20_000;

    /// <summary>Requests per player per minute to /npcs/{code}/chat and /speech/* (ASP.NET rate limiter).</summary>
    public int PermitPerMinute { get; set; } = 20;

    /// <summary>A provider call slower than this is abandoned and the scripted reply is used.</summary>
    public int TimeoutSeconds { get; set; } = 8;

    public int MaxMessageLength { get; set; } = 200;

    public int MaxReplyLength { get; set; } = 300;

    public int MaxAudioBytes { get; set; } = 1_000_000;

    public static bool IsValid(AiOptions o) =>
        o is not null
        && !string.IsNullOrWhiteSpace(o.ChatProvider)
        && !string.IsNullOrWhiteSpace(o.SpeechToTextProvider)
        && !string.IsNullOrWhiteSpace(o.TextToSpeechProvider)
        && o.DailyChatLimit is >= 1 and <= 100_000
        && o.DailySpeechToTextLimit is >= 1 and <= 100_000
        && o.DailyTextToSpeechCharacters is >= 1 and <= 10_000_000
        && o.PermitPerMinute is >= 1 and <= 1_000
        && o.TimeoutSeconds is >= 1 and <= 60
        && o.MaxMessageLength is >= 20 and <= 1_000
        && o.MaxReplyLength is >= 50 and <= 2_000
        && o.MaxAudioBytes is >= 10_000 and <= 10_000_000;
}

// ---------- providers (plug-in points) ----------

/// <summary>
/// Everything a chat provider may know about the turn. The server has already decided where the conversation
/// goes (<see cref="ScriptedReply"/>, from the data-driven dialogue graph); the provider only phrases the NPC's
/// answer inside the scenario. It never decides rewards or progress.
/// </summary>
public sealed record NpcChatContext(
    string NpcName,
    string NpcRole,
    string ScenarioTitle,
    string LevelCode,
    string NpcLine,
    IReadOnlyList<string> ExpectedReplies,
    string PlayerMessage,
    string ScriptedReply,
    string? MatchedQuality);

public interface IAiChatProvider
{
    /// <summary>Configuration name, e.g. "Offline". Compared case-insensitively with Ai:ChatProvider.</summary>
    string Name { get; }

    /// <summary>False when the provider cannot be used (e.g. its API key is missing).</summary>
    bool IsAvailable { get; }

    Task<string> ReplyAsync(NpcChatContext context, CancellationToken cancellationToken);
}

public interface ISpeechToTextProvider
{
    string Name { get; }

    bool IsAvailable { get; }

    /// <summary>Returns the recognised text (may be empty).</summary>
    Task<string> TranscribeAsync(byte[] audio, string contentType, string languageCode, CancellationToken cancellationToken);
}

public interface ITextToSpeechProvider
{
    string Name { get; }

    bool IsAvailable { get; }

    Task<SynthesizedAudio> SynthesizeAsync(string text, string languageCode, CancellationToken cancellationToken);
}

public sealed record SynthesizedAudio(byte[] Content, string ContentType);

// ---------- API contracts ----------

/// <param name="Message">What the player typed (or said). Empty with no <paramref name="NodeId"/> = start: get the NPC's greeting.</param>
/// <param name="NodeId">Node of the conversation the player is answering (from the previous response). Null = start.</param>
/// <param name="DialogueCode">Optional: which of the NPC's dialogues; default is the NPC's default dialogue.</param>
public sealed record NpcChatRequest(string? Message, string? NodeId, string? DialogueCode);

/// <param name="NodeId">Send this back as <c>nodeId</c> with the next message.</param>
/// <param name="Quality">best | ok | poor when the message matched an expected reply; null when not understood.</param>
/// <param name="Suggestions">Example replies the player can try at this point (empty when the conversation ended).</param>
/// <param name="Source">"offline" (scripted) or the provider's name.</param>
/// <param name="Fallback">True when a provider was configured but failed or timed out, so the scripted reply was used.</param>
public sealed record NpcChatResponse(
    string NpcCode,
    string NpcName,
    string DialogueCode,
    string Reply,
    string? ReplyTh,
    string NodeId,
    bool Ended,
    bool Understood,
    string? Quality,
    string? FeedbackTh,
    string? HintTh,
    IReadOnlyList<string> Suggestions,
    string Source,
    bool Fallback,
    int RemainingToday)
{
    /// <summary>Achievements earned by this request (Phase 8); empty when none.</summary>
    public IReadOnlyList<Achievements.AchievementEarnedDto> NewAchievements { get; init; } = [];
}

public sealed record AiStatusDto(
    string ChatProvider,
    string ChatMode,
    bool SpeechToTextAvailable,
    bool TextToSpeechAvailable,
    int DailyChatLimit,
    int MaxMessageLength);

public sealed record SynthesizeRequest(string? Text, string? LanguageCode);

public sealed record TranscriptionDto(string Text, string Source, int RemainingToday);

public interface INpcChatService
{
    Task<Common.Result<NpcChatResponse>> ChatAsync(Guid userId, string npcCode, NpcChatRequest request, CancellationToken cancellationToken);
}

public interface ISpeechService
{
    Task<Common.Result<TranscriptionDto>> TranscribeAsync(Guid userId, byte[] audio, string? contentType, string? languageCode, CancellationToken cancellationToken);

    Task<Common.Result<SynthesizedAudio>> SynthesizeAsync(Guid userId, SynthesizeRequest request, CancellationToken cancellationToken);
}

public interface IAiStatusProvider
{
    AiStatusDto GetStatus();
}
