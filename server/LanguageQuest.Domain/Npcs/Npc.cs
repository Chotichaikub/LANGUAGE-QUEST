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
}
