using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.World;

namespace LanguageQuest.Domain.Quests;

/// <summary>A data-driven quest. Its steps and learning content live in <see cref="QuestStep"/> rows.</summary>
public sealed class Quest
{
    public const int CodeMaxLength = 30;
    public const int TitleMaxLength = 100;
    public const int DescriptionMaxLength = 1000;

    private readonly List<QuestStep> _steps = [];

    private Quest()
    {
    }

    public int QuestId { get; private set; }

    public int LocationId { get; private set; }

    public Location? Location { get; private set; }

    /// <summary>Stable business key, e.g. "CITY-001". Unique.</summary>
    public string QuestCode { get; private set; } = string.Empty;

    public int LanguageId { get; private set; }

    public Language? Language { get; private set; }

    public CefrLevel LevelCode { get; private set; }

    public QuestType QuestType { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int RewardExp { get; private set; }

    public int RewardCoins { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<QuestStep> Steps => _steps;
}

/// <summary>One step of a quest. <see cref="ContentJson"/> holds the learning content (validated JSON).</summary>
public sealed class QuestStep
{
    public const int InstructionMaxLength = 500;

    private QuestStep()
    {
    }

    public int QuestStepId { get; private set; }

    public int QuestId { get; private set; }

    public int StepOrder { get; private set; }

    public QuestStepType StepType { get; private set; }

    public string Instruction { get; private set; } = string.Empty;

    public string ContentJson { get; private set; } = "{}";
}

/// <summary>Progress of one player on one quest. At most one row per (player, quest).</summary>
public sealed class PlayerQuest
{
    private PlayerQuest()
    {
    }

    public long PlayerQuestId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int QuestId { get; private set; }

    public Quest? Quest { get; private set; }

    public QuestStatus Status { get; private set; }

    /// <summary>0–100 learning score, set when the quest is completed (Phase 5).</summary>
    public int? Score { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }
}
