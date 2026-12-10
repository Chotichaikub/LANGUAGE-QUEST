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
    bool AllowTextFallback);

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
    IReadOnlyList<QuestStepDto> Steps);

/// <summary>Body of POST /quests/{quest}/steps/{stepOrder}/submit. Which field is needed depends on the step type.</summary>
/// <param name="Completed">Dialogue / Vocabulary: the player finished the step.</param>
/// <param name="OptionId">MultipleChoice: the chosen option id.</param>
/// <param name="Text">Speaking (text fallback) / Writing: what the player typed or said.</param>
public sealed record SubmitStepRequest(bool? Completed, string? OptionId, string? Text);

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
    bool CanComplete);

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
}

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

    Task<Result<QuestCompletionDto>> CompleteAsync(Guid userId, string questKey, CancellationToken cancellationToken);
}
