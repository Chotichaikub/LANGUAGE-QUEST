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

    // ---- MVP2 quest contract (M2.1). Owned by the content importer (content/<lang>/quests/*.json). ----

    /// <summary>Previous code (MVP1, e.g. "CITY-001"), still accepted by the API for old clients. Unique when set.</summary>
    public string? LegacyCode { get; private set; }

    /// <summary>JSON array of learning objectives (English).</summary>
    public string ObjectivesJson { get; private set; } = "[]";

    /// <summary>JSON array of skill tags, e.g. ["Listening","Speaking"].</summary>
    public string SkillsJson { get; private set; } = "[]";

    /// <summary>JSON object: location, npcRole, npcCode, context.</summary>
    public string ScenarioJson { get; private set; } = "{}";

    public int EstimatedMinutes { get; private set; } = 5;

    /// <summary>Score (0–100) needed to pass: 70 for quests, 75 for checkpoints (MVP2 §6).</summary>
    public int PassScore { get; private set; } = 70;

    public bool IsCheckpoint { get; private set; }

    /// <summary>Version of the content file; must increase whenever the content changes.</summary>
    public int ContentVersion { get; private set; } = 1;

    /// <summary>SHA-256 of the imported content file (detects changes).</summary>
    public string? ContentHash { get; private set; }

    public const int LegacyCodeMaxLength = CodeMaxLength;

    /// <summary>Creates a quest from a content file (importer only).</summary>
    public static Quest Create(int questId, string questCode) => new() { QuestId = questId, QuestCode = questCode, IsActive = true };

    /// <summary>Applies a content file to this quest (importer only). Steps are synced separately.</summary>
    public void ApplyContent(QuestContentValues v)
    {
        ArgumentNullException.ThrowIfNull(v);
        QuestCode = v.QuestCode;
        LegacyCode = v.LegacyCode;
        LocationId = v.LocationId;
        LanguageId = v.LanguageId;
        LevelCode = v.LevelCode;
        QuestType = v.QuestType;
        Title = v.Title;
        Description = v.Description;
        RewardExp = v.RewardExp;
        RewardCoins = v.RewardCoins;
        SortOrder = v.SortOrder;
        IsActive = v.IsActive;
        ObjectivesJson = v.ObjectivesJson;
        SkillsJson = v.SkillsJson;
        ScenarioJson = v.ScenarioJson;
        EstimatedMinutes = v.EstimatedMinutes;
        PassScore = v.PassScore;
        IsCheckpoint = v.IsCheckpoint;
        ContentVersion = v.ContentVersion;
        ContentHash = v.ContentHash;
    }
}

/// <summary>Everything a content file sets on a <see cref="Quest"/>.</summary>
public sealed record QuestContentValues(
    string QuestCode,
    string? LegacyCode,
    int LocationId,
    int LanguageId,
    CefrLevel LevelCode,
    QuestType QuestType,
    string Title,
    string? Description,
    int RewardExp,
    int RewardCoins,
    int SortOrder,
    bool IsActive,
    string ObjectivesJson,
    string SkillsJson,
    string ScenarioJson,
    int EstimatedMinutes,
    int PassScore,
    bool IsCheckpoint,
    int ContentVersion,
    string ContentHash);

/// <summary>MVP2: <see cref="QuestId"/> can be started only after <see cref="RequiredQuestId"/> is completed.</summary>
public sealed class QuestPrerequisite
{
    private QuestPrerequisite()
    {
    }

    public int QuestId { get; private set; }

    public int RequiredQuestId { get; private set; }

    public static QuestPrerequisite Create(int questId, int requiredQuestId)
    {
        if (questId == requiredQuestId) throw new ArgumentException("A quest cannot require itself.", nameof(requiredQuestId));
        return new QuestPrerequisite { QuestId = questId, RequiredQuestId = requiredQuestId };
    }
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

    public const int StepKeyMaxLength = 40;

    /// <summary>Stable id of the step inside its quest (content "id", e.g. "order-drink"); API accepts it instead of the order.</summary>
    public string StepKey { get; private set; } = string.Empty;

    public static QuestStep Create(int questStepId, int questId, int stepOrder) => new() { QuestStepId = questStepId, QuestId = questId, StepOrder = stepOrder };

    /// <summary>Applies a content step (importer only).</summary>
    public void ApplyContent(string stepKey, QuestStepType stepType, string instruction, string contentJson)
    {
        StepKey = stepKey;
        StepType = stepType;
        Instruction = instruction;
        ContentJson = contentJson;
    }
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

    /// <summary>
    /// MVP2 M2.3: the attempt ended below the pass score. No reward; the player can start the quest again.
    /// </summary>
    public void Fail(int score, DateTime finishedAtUtc)
    {
        if (Status != QuestStatus.InProgress)
        {
            throw new InvalidOperationException($"Quest is {Status}, not in progress.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(score, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100);
        Status = QuestStatus.Failed;
        Score = score;
        CompletedAt = finishedAtUtc;
    }

    /// <summary>MVP2 M2.3: a new attempt after a failed one starts from step 1 with no mistakes.</summary>
    public void Restart(DateTime startedAtUtc)
    {
        if (Status != QuestStatus.Failed)
        {
            throw new InvalidOperationException($"Only a failed quest can be restarted (it is {Status}).");
        }

        Status = QuestStatus.InProgress;
        StartedAt = startedAtUtc;
        CompletedAt = null;
        Score = null;
        CurrentStepOrder = 1;
        MistakeCount = 0;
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
/// MVP2: best result of a player on one step of a quest run (attempts, score 0–100, dimension scores).
/// Answers themselves are not stored (minimal personal data).
/// </summary>
public sealed class PlayerQuestStep
{
    private PlayerQuestStep()
    {
    }

    public long PlayerQuestStepId { get; private set; }

    public long PlayerQuestId { get; private set; }

    public int StepOrder { get; private set; }

    public int Attempts { get; private set; }

    public bool Passed { get; private set; }

    public int BestScore { get; private set; }

    /// <summary>JSON object of dimension → score of the best attempt, e.g. {"taskCompletion":100,"pragmatics":50}.</summary>
    public string DimensionsJson { get; private set; } = "{}";

    /// <summary>M2.3: score of the first try (what the player could do without help). Null until the first attempt.</summary>
    public int? FirstScore { get; private set; }

    /// <summary>M2.3: dimension scores of the first try; the quest result is built from these.</summary>
    public string FirstDimensionsJson { get; private set; } = "{}";

    public DateTime? PassedAt { get; private set; }

    public static PlayerQuestStep Start(long playerQuestId, int stepOrder) => new() { PlayerQuestId = playerQuestId, StepOrder = stepOrder };

    public void RecordAttempt(bool passed, int score, string dimensionsJson, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(score, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100);
        Attempts++;
        if (FirstScore is null)
        {
            FirstScore = score;
            FirstDimensionsJson = string.IsNullOrWhiteSpace(dimensionsJson) ? "{}" : dimensionsJson;
        }

        if (score >= BestScore)
        {
            BestScore = score;
            DimensionsJson = string.IsNullOrWhiteSpace(dimensionsJson) ? "{}" : dimensionsJson;
        }

        if (passed && !Passed)
        {
            Passed = true;
            PassedAt = nowUtc;
        }
    }
}

/// <summary>
/// MVP2 M2.3: one finished run of a quest (passed or failed) — the auditable assessment record (MVP2 §6/§9).
/// Unique per (PlayerQuestId, AttemptNumber), so a retried "complete" request cannot write it twice.
/// </summary>
public sealed class QuestAttempt
{
    private QuestAttempt()
    {
    }

    public long QuestAttemptId { get; private set; }

    public long PlayerQuestId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int QuestId { get; private set; }

    public int AttemptNumber { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime FinishedAt { get; private set; }

    public int Score { get; private set; }

    public int PassScore { get; private set; }

    public bool Passed { get; private set; }

    public int MistakeCount { get; private set; }

    /// <summary>Dimension → score (0–100) averaged over the graded steps' first tries.</summary>
    public string DimensionsJson { get; private set; } = "{}";

    /// <summary>Quest content version that was played (content can change later).</summary>
    public int ContentVersion { get; private set; }

    public static QuestAttempt Record(
        long playerQuestId, Guid playerId, int questId, int attemptNumber, DateTime startedAtUtc, DateTime finishedAtUtc,
        int score, int passScore, int mistakeCount, string dimensionsJson, int contentVersion)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attemptNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(score, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100);
        return new QuestAttempt
        {
            PlayerQuestId = playerQuestId,
            PlayerId = playerId,
            QuestId = questId,
            AttemptNumber = attemptNumber,
            StartedAt = startedAtUtc,
            FinishedAt = finishedAtUtc,
            Score = score,
            PassScore = passScore,
            Passed = score >= passScore,
            MistakeCount = mistakeCount,
            DimensionsJson = string.IsNullOrWhiteSpace(dimensionsJson) ? "{}" : dimensionsJson,
            ContentVersion = contentVersion,
        };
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
