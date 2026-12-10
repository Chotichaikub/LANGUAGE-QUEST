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

    /// <summary>Step the player must pass next (1-based). Greater than the step count = all steps passed.</summary>
    public int CurrentStepOrder { get; private set; } = 1;

    /// <summary>Wrong answers so far; lowers the score (see QuestScoring).</summary>
    public int MistakeCount { get; private set; }

    public static PlayerQuest Start(Guid playerId, int questId, DateTime startedAtUtc)
    {
        if (startedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Timestamps must be UTC.", nameof(startedAtUtc));
        }

        return new PlayerQuest
        {
            PlayerId = playerId,
            QuestId = questId,
            Status = QuestStatus.InProgress,
            StartedAt = startedAtUtc,
            CurrentStepOrder = 1,
            MistakeCount = 0,
        };
    }

    public bool AllStepsPassed(int stepCount) => CurrentStepOrder > stepCount;

    /// <summary>Records an attempt on the current step: passing moves to the next step, failing counts a mistake.</summary>
    public void RecordAttempt(int stepOrder, bool passed)
    {
        if (Status != QuestStatus.InProgress)
        {
            throw new InvalidOperationException($"Quest is {Status}, not in progress.");
        }

        if (stepOrder != CurrentStepOrder)
        {
            throw new InvalidOperationException($"Step {stepOrder} is not the current step ({CurrentStepOrder}).");
        }

        if (passed)
        {
            CurrentStepOrder++;
        }
        else
        {
            MistakeCount++;
        }
    }

    public void Complete(int score, DateTime completedAtUtc)
    {
        if (Status != QuestStatus.InProgress)
        {
            throw new InvalidOperationException($"Quest is {Status}, not in progress.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(score, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100);
        Status = QuestStatus.Completed;
        Score = score;
        CompletedAt = completedAtUtc;
    }
}

/// <summary>
/// Ledger of granted rewards. A unique index on (PlayerId, QuestId, Source) makes the database itself refuse
/// a second reward for the same quest, even under concurrent requests (handoff §4/§10 idempotent rewards).
/// </summary>
public sealed class RewardTransaction
{
    public const int SourceMaxLength = 30;
    public const string QuestCompletionSource = "QuestCompletion";

    private RewardTransaction()
    {
    }

    public long RewardTransactionId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int QuestId { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public int Exp { get; private set; }

    public int Coins { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static RewardTransaction ForQuest(Guid playerId, int questId, int exp, int coins, DateTime createdAtUtc) => new()
    {
        PlayerId = playerId,
        QuestId = questId,
        Source = QuestCompletionSource,
        Exp = exp,
        Coins = coins,
        CreatedAt = createdAtUtc,
    };
}
