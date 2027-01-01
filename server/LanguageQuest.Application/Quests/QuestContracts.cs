using LanguageQuest.Application.Common;

namespace LanguageQuest.Application.Quests;

/// <summary>
/// One quest step as sent to the client. A flat, typed shape (not free JSON) so Unity's JsonUtility can read it.
/// Only the fields of <see cref="StepType"/> are set. Answers (correct option, expected phrases) are never included.
/// </summary>
public sealed record QuestStepDto(
    int StepOrder,
    string StepType,
    string Instruction,
    string? NpcCode,
    string? DialogueCode,
    IReadOnlyList<VocabularyWordDto> Words,
    string? Question,
    IReadOnlyList<ChoiceOptionDto> Options,
    string? HintTh,
    string? Prompt,
    bool AllowTextFallback)
{
    // ---- MVP2 (M2.1), additive ----

    /// <summary>Stable step id; POST .../steps/{stepKey}/submit accepts it instead of the order.</summary>
    public string StepKey { get; init; } = string.Empty;

    /// <summary>Listening: text of what is heard (shown until audio exists).</summary>
    public string? Transcript { get; init; }

    public string? StimulusKey { get; init; }

    /// <summary>MatchVocabulary: items to match (content order).</summary>
    public IReadOnlyList<ChoiceOptionDto> MatchLeft { get; init; } = [];

    /// <summary>MatchVocabulary: meanings in shuffled order, with ids that do not reveal the pairs.</summary>
    public IReadOnlyList<ChoiceOptionDto> MatchRight { get; init; } = [];

    /// <summary>ArrangeSentence: shuffled word tiles.</summary>
    public IReadOnlyList<ChoiceOptionDto> Tiles { get; init; } = [];

    /// <summary>RolePlay (M2.5): number of NPC lines to answer. Prompt = scenario, HintTh = goal.</summary>
    public int TurnCount { get; init; }
}

public sealed record VocabularyWordDto(string Word, string MeaningTh, string? Example);

public sealed record ChoiceOptionDto(string Id, string Text);

/// <param name="Status">Locked | Available | InProgress | Completed | Failed for the calling player.</param>
/// <param name="CurrentStepOrder">Next step to pass (StepCount + 1 = all passed); 0 when not started.</param>
public sealed record QuestDetailDto(
    int QuestId,
    string QuestCode,
    string Title,
    string? Description,
    string LevelCode,
    string QuestType,
    string ZoneCode,
    string LocationCode,
    int RewardExp,
    int RewardCoins,
    string Status,
    int CurrentStepOrder,
    int MistakeCount,
    int? Score,
    bool CanComplete,
    IReadOnlyList<QuestStepDto> Steps)
{
    // ---- MVP2 quest contract (M2.1), additive ----
    public IReadOnlyList<string> Objectives { get; init; } = [];

    public IReadOnlyList<string> Skills { get; init; } = [];

    public QuestScenarioDto? Scenario { get; init; }

    public int EstimatedMinutes { get; init; }

    public int PassScore { get; init; }

    public bool IsCheckpoint { get; init; }

    /// <summary>Codes of the quests that must be completed first.</summary>
    public IReadOnlyList<string> Prerequisites { get; init; } = [];

    /// <summary>Prerequisites not completed yet (why the quest is locked).</summary>
    public IReadOnlyList<string> MissingPrerequisites { get; init; } = [];
}

public sealed record QuestScenarioDto(string? Location, string? NpcRole, string? NpcCode, string? Context);

/// <summary>Body of POST /quests/{quest}/steps/{stepOrder}/submit. Which field is needed depends on the step type.</summary>
/// <param name="Completed">Dialogue / Vocabulary: the player finished the step.</param>
/// <param name="OptionId">MultipleChoice: the chosen option id.</param>
/// <param name="Text">Speaking (text fallback) / Writing: what the player typed or said.</param>
/// <param name="Matches">MatchVocabulary: "leftId:rightId" pairs.</param>
/// <param name="Order">ArrangeSentence: tile ids in the chosen order.</param>
/// <param name="ConversationId">RolePlay (M2.5): the finished conversation from POST /ai/conversations.</param>
public sealed record SubmitStepRequest(bool? Completed, string? OptionId, string? Text, IReadOnlyList<string>? Matches = null, IReadOnlyList<string>? Order = null, string? ConversationId = null);

/// <param name="AlreadyPassed">The step had been passed before (retried request); nothing changed.</param>
/// <param name="SampleAnswer">Model answer, shown after a Speaking step is passed.</param>
public sealed record StepResultDto(
    int StepOrder,
    bool Passed,
    bool AlreadyPassed,
    string? FeedbackTh,
    string? SampleAnswer,
    int CurrentStepOrder,
    int MistakeCount,
    bool CanComplete)
{
    /// <summary>Score of this attempt, 0–100 (MVP2).</summary>
    public int Score { get; init; }

    /// <summary>Dimension scores of this attempt (MVP2 §6), e.g. taskCompletion, meaning, pragmatics.</summary>
    public IReadOnlyList<DimensionScoreDto> Dimensions { get; init; } = [];
}

public sealed record DimensionScoreDto(string Name, int Score);

public sealed record PlayerStatsDto(int PlayerLevel, long TotalExp, long Coins, long ExpForNextLevel);

/// <param name="AlreadyCompleted">The quest had been completed before (retried request): no second reward.</param>
public sealed record QuestCompletionDto(
    string QuestCode,
    string Status,
    int Score,
    int RewardExp,
    int RewardCoins,
    bool AlreadyCompleted,
    bool LeveledUp,
    PlayerStatsDto Player)
{
    /// <summary>Achievements earned by this request (Phase 8); empty when none.</summary>
    public IReadOnlyList<Achievements.AchievementEarnedDto> NewAchievements { get; init; } = [];

    // ---- MVP2 M2.3 assessment, additive ----

    /// <summary>Score ≥ pass score. False: Status is "Failed", no reward, start the quest again to retry.</summary>
    public bool Passed { get; init; } = true;

    public int PassScore { get; init; }

    /// <summary>1 for the first try of this quest, 2 for the second …</summary>
    public int AttemptNumber { get; init; }

    public bool IsCheckpoint { get; init; }

    /// <summary>Dimension scores of this try (first try of each graded step), e.g. meaning, grammar, pragmatics.</summary>
    public IReadOnlyList<DimensionScoreDto> Dimensions { get; init; } = [];

    public IReadOnlyList<string> StrengthsTh { get; init; } = [];

    public IReadOnlyList<string> TipsTh { get; init; } = [];

    /// <summary>Steps that were hard on the first try, with the model answer to study.</summary>
    public IReadOnlyList<ReviewItemDto> Review { get; init; } = [];
}

public sealed record ReviewItemDto(int StepOrder, string Instruction, string ModelAnswer);

/// <summary>GET /quests/{quest}/attempts: the assessment history of one quest (MVP2 M2.3, auditable results).</summary>
public sealed record QuestAttemptDto(
    int AttemptNumber,
    DateTime StartedAt,
    DateTime FinishedAt,
    int Score,
    int PassScore,
    bool Passed,
    int MistakeCount,
    int ContentVersion,
    IReadOnlyList<DimensionScoreDto> Dimensions);

/// <summary>
/// Quest engine (handoff §4): LOCKED → AVAILABLE → IN_PROGRESS → COMPLETED. Answers are evaluated on the server
/// and rewards are granted once, in a transaction. <paramref name="questKey"/> is the quest id or code.
/// </summary>
public interface IQuestService
{
    Task<Result<QuestDetailDto>> GetAsync(Guid userId, string questKey, CancellationToken cancellationToken);

    Task<Result<QuestDetailDto>> StartAsync(Guid userId, string questKey, CancellationToken cancellationToken);

    Task<Result<StepResultDto>> SubmitStepAsync(
        Guid userId, string questKey, int stepOrder, SubmitStepRequest request, CancellationToken cancellationToken);

    /// <summary>Same as <see cref="SubmitStepAsync(Guid, string, int, SubmitStepRequest, CancellationToken)"/> with the step's key (MVP2).</summary>
    Task<Result<StepResultDto>> SubmitStepByKeyAsync(
        Guid userId, string questKey, string stepKey, SubmitStepRequest request, CancellationToken cancellationToken);

    /// <summary>Learning path for the Quest Board (MVP2): quests grouped by CEFR level with the player's status.</summary>
    Task<Result<IReadOnlyList<QuestAttemptDto>>> GetAttemptsAsync(Guid userId, string questKey, CancellationToken cancellationToken);

    Task<Result<QuestPathDto>> GetPathAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<QuestCompletionDto>> CompleteAsync(Guid userId, string questKey, CancellationToken cancellationToken);
}

// ---- MVP2 learning path (GET /api/v1/quests/path) ----

/// <param name="Playable">The quest has steps (planned quests are listed but cannot be started yet).</param>
public sealed record QuestPathItemDto(
    string QuestCode,
    string Title,
    string LevelCode,
    string ZoneCode,
    string? NpcRole,
    int EstimatedMinutes,
    int RewardExp,
    int RewardCoins,
    string Status,
    bool Playable,
    bool IsCheckpoint,
    int StepCount,
    int? Score,
    IReadOnlyList<string> Skills,
    IReadOnlyList<string> MissingPrerequisites);

public sealed record QuestPathLevelDto(string LevelCode, int Completed, int Total, IReadOnlyList<QuestPathItemDto> Quests);

public sealed record QuestPathDto(IReadOnlyList<QuestPathLevelDto> Levels);
