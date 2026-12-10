namespace LanguageQuest.Application.Dialogues;

/// <param name="DefaultDialogueCode">Dialogue started when the player talks to this NPC in the requested language; null if none.</param>
public sealed record NpcDto(
    string NpcCode,
    string DisplayName,
    string Role,
    string LocationCode,
    string? DefaultDialogueCode);

/// <summary>A guided conversation ready for the client: a graph of nodes starting at <see cref="StartNodeId"/>.</summary>
public sealed record DialogueDto(
    string DialogueCode,
    string Title,
    string NpcCode,
    string NpcName,
    string LanguageCode,
    string LevelCode,
    string Mode,
    string? QuestCode,
    string StartNodeId,
    IReadOnlyList<DialogueNodeDto> Nodes);

/// <param name="Next">Node to continue to when the node has no choices (null with <paramref name="End"/> = true).</param>
public sealed record DialogueNodeDto(
    string Id,
    string Text,
    string? TranslationTh,
    string? HintTh,
    string? Next,
    bool End,
    IReadOnlyList<DialogueChoiceDto> Choices);

/// <param name="Quality">best | ok | poor. Practice feedback only: rewards are decided by the server (Phase 5).</param>
public sealed record DialogueChoiceDto(
    string Id,
    string Text,
    string? TranslationTh,
    string Quality,
    string? FeedbackTh,
    string Next);

/// <summary>Query string of GET /api/v1/npcs. All optional; language defaults to English.</summary>
public sealed record NpcFilter(string? LocationCode, string? LanguageCode);

public interface IDialogueQueries
{
    /// <summary>Active NPCs (optionally of one location) with their default dialogue in the language. Validation / NotFound errors.</summary>
    Task<Common.Result<IReadOnlyList<NpcDto>>> GetNpcsAsync(NpcFilter filter, CancellationToken cancellationToken);

    /// <summary>One active dialogue as a validated node graph. NotFound for unknown/inactive codes.</summary>
    Task<Common.Result<DialogueDto>> GetDialogueAsync(string dialogueCode, CancellationToken cancellationToken);
}
