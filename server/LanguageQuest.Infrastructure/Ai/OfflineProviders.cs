using LanguageQuest.Application.Ai;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>No network, no key, no cost: the NPC says the scripted reply from the dialogue graph.</summary>
internal sealed class OfflineChatProvider : IAiChatProvider
{
    public string Name => AiOptions.Offline;

    public bool IsAvailable => true;

    public Task<string> ReplyAsync(NpcChatContext context, CancellationToken cancellationToken) =>
        Task.FromResult(context.ScriptedReply);
}

/// <summary>Placeholder until a speech provider is chosen: reports "not available" (the client hides the mic button).</summary>
internal sealed class OfflineSpeechToTextProvider : ISpeechToTextProvider
{
    public string Name => AiOptions.Offline;

    public bool IsAvailable => false;

    public Task<string> TranscribeAsync(byte[] audio, string contentType, string languageCode, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Offline speech-to-text is not available.");
}

/// <summary>Placeholder until a speech provider is chosen: reports "not available" (the client hides the listen button).</summary>
internal sealed class OfflineTextToSpeechProvider : ITextToSpeechProvider
{
    public string Name => AiOptions.Offline;

    public bool IsAvailable => false;

    public Task<SynthesizedAudio> SynthesizeAsync(string text, string languageCode, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Offline text-to-speech is not available.");
}
