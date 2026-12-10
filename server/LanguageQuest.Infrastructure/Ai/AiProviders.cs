using LanguageQuest.Application.Ai;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>
/// Picks the configured providers by name (Ai:ChatProvider, Ai:SpeechToTextProvider, Ai:TextToSpeechProvider).
/// An unknown or unavailable provider (e.g. no API key) falls back to Offline with one warning in the log,
/// so a missing key never stops the game.
/// </summary>
internal sealed partial class AiProviders : IAiStatusProvider
{
    public AiProviders(
        IOptions<AiOptions> options,
        IEnumerable<IAiChatProvider> chat,
        IEnumerable<ISpeechToTextProvider> speechToText,
        IEnumerable<ITextToSpeechProvider> textToSpeech,
        ILogger<AiProviders> logger)
    {
        Options = options.Value;
        Chat = Pick(chat, Options.ChatProvider, "Ai:ChatProvider", logger) ?? new OfflineChatProvider();
        SpeechToText = Pick(speechToText, Options.SpeechToTextProvider, "Ai:SpeechToTextProvider", logger) ?? new OfflineSpeechToTextProvider();
        TextToSpeech = Pick(textToSpeech, Options.TextToSpeechProvider, "Ai:TextToSpeechProvider", logger) ?? new OfflineTextToSpeechProvider();
    }

    public AiOptions Options { get; }

    public IAiChatProvider Chat { get; }

    public ISpeechToTextProvider SpeechToText { get; }

    public ITextToSpeechProvider TextToSpeech { get; }

    public bool ChatIsOffline => IsOffline(Chat.Name);

    public AiStatusDto GetStatus() => new(
        Chat.Name.ToLowerInvariant(),
        ChatIsOffline ? "scripted" : "ai",
        SpeechToText.IsAvailable,
        TextToSpeech.IsAvailable,
        Options.DailyChatLimit,
        Options.MaxMessageLength);

    public static bool IsOffline(string? name) => string.Equals(name, AiOptions.Offline, StringComparison.OrdinalIgnoreCase);

    private static T? Pick<T>(IEnumerable<T> providers, string configured, string setting, ILogger logger)
        where T : class
    {
        if (IsOffline(configured)) return null;

        var match = providers.FirstOrDefault(p => string.Equals(NameOf(p), configured, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            LogUnknown(logger, setting, configured);
            return null;
        }

        if (!AvailableOf(match))
        {
            LogUnavailable(logger, setting, configured);
            return null;
        }

        return match;
    }

    private static string NameOf(object p) => p switch
    {
        IAiChatProvider c => c.Name,
        ISpeechToTextProvider s => s.Name,
        ITextToSpeechProvider t => t.Name,
        _ => string.Empty,
    };

    private static bool AvailableOf(object p) => p switch
    {
        IAiChatProvider c => c.IsAvailable,
        ISpeechToTextProvider s => s.IsAvailable,
        ITextToSpeechProvider t => t.IsAvailable,
        _ => false,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Setting} = '{Provider}' is not a known provider. Using Offline.")]
    private static partial void LogUnknown(ILogger logger, string setting, string provider);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Setting} = '{Provider}' is not available (API key missing?). Using Offline.")]
    private static partial void LogUnavailable(ILogger logger, string setting, string provider);
}
