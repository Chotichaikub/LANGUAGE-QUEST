using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>
/// Speech-to-text / text-to-speech gateway (Phase 7). While no provider is configured both report
/// 503 speech_unavailable (the client hides the mic and listen buttons). Validation and daily quotas are
/// already enforced, so plugging in a provider later needs no API change.
/// </summary>
internal sealed partial class SpeechService(
    LanguageQuestDbContext db,
    AiProviders providers,
    TimeProvider time,
    ILogger<SpeechService> logger) : ISpeechService
{
    public static readonly IReadOnlyList<string> AudioContentTypes = ["audio/wav", "audio/x-wav", "audio/ogg", "audio/webm", "audio/mpeg"];

    public const int MaxSynthesizeLength = 300;

    public async Task<Result<TranscriptionDto>> TranscribeAsync(Guid userId, byte[] audio, string? contentType, string? languageCode, CancellationToken cancellationToken)
    {
        var provider = providers.SpeechToText;
        if (!provider.IsAvailable) return Unavailable("Speech-to-text");

        var type = (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (!AudioContentTypes.Contains(type))
        {
            return Error.Validation("contentType", $"Audio must be one of: {string.Join(", ", AudioContentTypes)}.");
        }

        if (audio is null || audio.Length == 0) return Error.Validation("audio", "Audio is empty.");
        if (audio.Length > providers.Options.MaxAudioBytes)
        {
            return Error.Validation("audio", $"Audio must be at most {providers.Options.MaxAudioBytes} bytes.");
        }

        if (await AiUsageMeter.PlayerIdAsync(db, userId, cancellationToken).ConfigureAwait(false) is not { } playerId)
        {
            return new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var usage = await AiUsageMeter.TodayAsync(db, playerId, now, cancellationToken).ConfigureAwait(false);
        if (usage.SpeechToTextRequests >= providers.Options.DailySpeechToTextLimit)
        {
            return new Error(ErrorType.TooManyRequests, "speech_daily_limit", "Daily speech-to-text limit reached. Try again tomorrow.");
        }

        string text;
        try
        {
            text = await provider.TranscribeAsync(audio, type, Language(languageCode), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, "speech-to-text", provider.Name, ex);
            return Unavailable("Speech-to-text");
        }

        usage.AddSpeechToText(now);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new TranscriptionDto((text ?? string.Empty).Trim(), provider.Name.ToLowerInvariant(),
            Math.Max(0, providers.Options.DailySpeechToTextLimit - usage.SpeechToTextRequests));
    }

    public async Task<Result<SynthesizedAudio>> SynthesizeAsync(Guid userId, SynthesizeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var provider = providers.TextToSpeech;
        if (!provider.IsAvailable) return Unavailable("Text-to-speech");

        var text = (request.Text ?? string.Empty).Trim();
        if (text.Length == 0) return Error.Validation("text", "Text is required.");
        if (text.Length > MaxSynthesizeLength) return Error.Validation("text", $"Text must be at most {MaxSynthesizeLength} characters.");

        if (await AiUsageMeter.PlayerIdAsync(db, userId, cancellationToken).ConfigureAwait(false) is not { } playerId)
        {
            return new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var usage = await AiUsageMeter.TodayAsync(db, playerId, now, cancellationToken).ConfigureAwait(false);
        if (usage.TextToSpeechCharacters + text.Length > providers.Options.DailyTextToSpeechCharacters)
        {
            return new Error(ErrorType.TooManyRequests, "speech_daily_limit", "Daily text-to-speech limit reached. Try again tomorrow.");
        }

        SynthesizedAudio audio;
        try
        {
            audio = await provider.SynthesizeAsync(text, Language(request.LanguageCode), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, "text-to-speech", provider.Name, ex);
            return Unavailable("Text-to-speech");
        }

        usage.AddTextToSpeech(text.Length, now);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return audio;
    }

    private static string Language(string? code) =>
        string.IsNullOrWhiteSpace(code) ? Domain.Languages.Language.English : code.Trim().ToLowerInvariant();

    private static Error Unavailable(string what) =>
        new(ErrorType.Unavailable, "speech_unavailable", $"{what} is not available right now. Type your answer instead.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Kind} provider {Provider} failed.")]
    private static partial void LogFailed(ILogger logger, string kind, string provider, Exception exception);
}
