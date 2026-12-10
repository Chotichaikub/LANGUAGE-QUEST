using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.World;

namespace LanguageQuest.Domain.Npcs;

/// <summary>
/// A non-player character placed at a <see cref="Location"/>. <see cref="NpcCode"/> is the stable key shared
/// with Unity scenes and with Conversations.NPCCode (handoff §10 Phase B).
/// </summary>
public sealed class Npc
{
    public const int CodeMaxLength = 30;
    public const int NameMaxLength = 50;

    private Npc()
    {
    }

    public int NpcId { get; private set; }

    /// <summary>Stable business key, e.g. "BARISTA". Unique.</summary>
    public string NpcCode { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public NpcRole Role { get; private set; }

    public int LocationId { get; private set; }

    public Location? Location { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>MVP2: NPCs from content/en/npcs.json (identity id from the database).</summary>
    /// <param name="npcId">Not database-generated (like the seed data): the importer passes max + 1.</param>
    public static Npc Create(string npcCode, int npcId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(npcCode);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(npcId);
        return new Npc { NpcId = npcId, NpcCode = npcCode, IsActive = true };
    }

    public void ApplyContent(string displayName, NpcRole role, int locationId, int sortOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        DisplayName = displayName;
        Role = role;
        LocationId = locationId;
        SortOrder = sortOrder;
        IsActive = true;
    }
}

/// <summary>
/// Data-driven conversation content for an NPC in one language. <see cref="ContentJson"/> holds the node graph
/// (lines, Thai translations, hints, choices, feedback); its shape is validated by the Application layer.
/// </summary>
public sealed class Dialogue
{
    public const int CodeMaxLength = 40;
    public const int TitleMaxLength = 100;

    private Dialogue()
    {
    }

    public int DialogueId { get; private set; }

    /// <summary>Stable business key, e.g. "DLG-CITY-001-ORDER". Unique.</summary>
    public string DialogueCode { get; private set; } = string.Empty;

    public int NpcId { get; private set; }

    public Npc? Npc { get; private set; }

    public int LanguageId { get; private set; }

    /// <summary>Optional link to the quest this conversation belongs to (used by the quest engine, Phase 5).</summary>
    public int? QuestId { get; private set; }

    public CefrLevel LevelCode { get; private set; }

    public ConversationMode Mode { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string ContentJson { get; private set; } = "{}";

    /// <summary>Lower = offered first when the player talks to the NPC.</summary>
    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>MVP2: guided dialogues from content/en/dialogues/*.json (identity id from the database).</summary>
    /// <param name="dialogueId">Not database-generated (like the seed data): the importer passes max + 1.</param>
    public static Dialogue Create(string dialogueCode, int dialogueId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dialogueCode);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dialogueId);
        return new Dialogue { DialogueId = dialogueId, DialogueCode = dialogueCode, Mode = ConversationMode.Guided, IsActive = true };
    }

    public void ApplyContent(int npcId, int languageId, int? questId, CefrLevel level, string title, string contentJson, int sortOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentJson);
        NpcId = npcId;
        LanguageId = languageId;
        QuestId = questId;
        LevelCode = level;
        Mode = ConversationMode.Guided;
        Title = title;
        ContentJson = contentJson;
        SortOrder = sortOrder;
        IsActive = true;
    }
}
