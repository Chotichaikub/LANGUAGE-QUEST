using LanguageQuest.Application.Common;
using LanguageQuest.Domain.Learning;

namespace LanguageQuest.Application.Learning;

public sealed record VocabularyDto(
    int VocabularyId,
    string Word,
    string? Pronunciation,
    string MeaningTh,
    string? ExampleSentence,
    string? AudioUrl,
    string LevelCode,
    string Category);

/// <summary>Query of GET /api/v1/vocabulary. All optional; language defaults to English.</summary>
public sealed record VocabularyFilter(string? LanguageCode, string? LevelCode, string? Category);

/// <summary>A review card: the word without its meaning; the player picks the meaning from <see cref="Options"/>.</summary>
public sealed record ReviewItemDto(
    int VocabularyId,
    string Word,
    string? Pronunciation,
    string? ExampleSentence,
    int Box,
    DateTime NextReviewAt,
    IReadOnlyList<ReviewOptionDto> Options);

public sealed record ReviewOptionDto(int VocabularyId, string MeaningTh);

/// <param name="NextDueAt">When the next word becomes due (null if the player has no words).</param>
public sealed record ReviewQueueDto(int DueCount, DateTime? NextDueAt, IReadOnlyList<ReviewItemDto> Items);

/// <summary>Body of POST /api/v1/learning/review: the word and the meaning the player picked.</summary>
public sealed record ReviewAnswerRequest(int VocabularyId, int ChosenVocabularyId);

public sealed record ReviewResultDto(
    int VocabularyId,
    bool Correct,
    string Word,
    string MeaningTh,
    string? ExampleSentence,
    int Box,
    int MasteryScore,
    DateTime NextReviewAt)
{
    /// <summary>Achievements earned by this request (Phase 8); empty when none.</summary>
    public IReadOnlyList<Achievements.AchievementEarnedDto> NewAchievements { get; init; } = [];
}

/// <param name="Score">0–100: average of the last attempts of this skill; 0 with Attempts = 0 means no data yet.</param>
public sealed record SkillProgressDto(string Skill, int Score, int Attempts);

public sealed record VocabularySummaryDto(int Learned, int Mastered, int Due);

public sealed record MistakeSummaryDto(string MistakeType, int Count);

public sealed record LearningProgressDto(
    IReadOnlyList<SkillProgressDto> Skills,
    VocabularySummaryDto Vocabulary,
    IReadOnlyList<MistakeSummaryDto> RecentMistakes);

/// <param name="Kind">Quest | Review.</param>
public sealed record RecommendationDto(string Kind, string? QuestCode, string Title, string ReasonTh, string? Skill);

public interface ILearningService
{
    Task<Result<IReadOnlyList<VocabularyDto>>> GetVocabularyAsync(VocabularyFilter filter, CancellationToken cancellationToken);

    Task<Result<ReviewQueueDto>> GetReviewQueueAsync(Guid userId, int limit, CancellationToken cancellationToken);

    Task<Result<ReviewResultDto>> SubmitReviewAsync(Guid userId, ReviewAnswerRequest request, CancellationToken cancellationToken);

    Task<Result<LearningProgressDto>> GetProgressAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<RecommendationDto>>> GetRecommendationsAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Engine rules of the learning engine (pure, unit-tested).</summary>
public static class LearningRules
{
    /// <summary>Skill score = average of the last N measurements of that skill.</summary>
    public const int ScoreWindow = 20;

    /// <summary>Mistakes counted for weak areas: the last 30 days.</summary>
    public static readonly TimeSpan MistakeWindow = TimeSpan.FromDays(30);

    public const int DefaultReviewLimit = 10;
    public const int MaxReviewLimit = 30;
    public const int ReviewOptionCount = 4;

    /// <summary>Skills a quest step trains (handoff §6, split in MVP2 M2.3). Speaking is typed for now and still counts as Speaking.</summary>
    public static IReadOnlyList<SkillType> SkillsFor(string stepType) => stepType switch
    {
        "Dialogue" => [SkillType.Listening, SkillType.Reading],
        "Vocabulary" => [SkillType.Vocabulary],
        "MultipleChoice" => [SkillType.Reading],
        "Listening" => [SkillType.Listening],
        "Speaking" => [SkillType.Speaking],
        "Writing" => [SkillType.Writing],
        "MatchVocabulary" => [SkillType.Vocabulary],
        "ArrangeSentence" => [SkillType.Grammar, SkillType.Reading],
        "RolePlay" => [SkillType.Speaking, SkillType.Listening, SkillType.Pragmatics],
        _ => [],
    };

    /// <summary>
    /// MVP2 M2.3: skill measurements of one checked step. Every skill of the step type gets the step score; rubric
    /// dimensions that are skills (grammar, vocabulary, pragmatics, listening, reading) add their own score, and a
    /// politeness question also measures pragmatics. Dimension scores win over the step score for the same skill.
    /// </summary>
    public static IReadOnlyDictionary<SkillType, int> Measure(string stepType, int score, IReadOnlyDictionary<string, int>? dimensions, string? mistakeType)
    {
        var result = new Dictionary<SkillType, int>();
        foreach (var skill in SkillsFor(stepType)) result[skill] = score;
        foreach (var (name, value) in dimensions ?? new Dictionary<string, int>())
        {
            if (SkillForDimension(name) is { } skill) result[skill] = Math.Clamp(value, 0, 100);
        }

        if (string.Equals(mistakeType, nameof(MistakeType.Politeness), StringComparison.OrdinalIgnoreCase)) result[SkillType.Pragmatics] = score;
        return result;
    }

    public static SkillType? SkillForDimension(string dimension) => dimension switch
    {
        "grammar" => SkillType.Grammar,
        "vocabulary" => SkillType.Vocabulary,
        "pragmatics" => SkillType.Pragmatics,
        "listening" => SkillType.Listening,
        "reading" => SkillType.Reading,
        _ => null,
    };

    /// <summary>Mistake type of a failed step: from the step content when given, otherwise by step type.</summary>
    public static MistakeType MistakeFor(string stepType, string? contentMistakeType)
    {
        if (!string.IsNullOrWhiteSpace(contentMistakeType)
            && Enum.TryParse<MistakeType>(contentMistakeType, ignoreCase: true, out var fromContent)
            && Enum.IsDefined(fromContent))
        {
            return fromContent;
        }

        return stepType switch
        {
            "MultipleChoice" => MistakeType.Grammar,
            "Listening" => MistakeType.Comprehension,
            "ArrangeSentence" => MistakeType.Grammar,
            _ => MistakeType.Vocabulary,
        };
    }

    public static int AverageScore(IReadOnlyCollection<int> scores) =>
        scores.Count == 0 ? 0 : (int)Math.Round(scores.Average(), MidpointRounding.AwayFromZero);

    /// <summary>
    /// Weakest skills first: skills with data, ordered by score then fewer attempts; skills without data come last.
    /// </summary>
    public static IReadOnlyList<SkillProgressDto> WeakestFirst(IEnumerable<SkillProgressDto> skills) =>
        [.. skills.OrderBy(s => s.Attempts == 0 ? 1 : 0).ThenBy(s => s.Score).ThenBy(s => s.Attempts)];

    public static string SkillNameTh(SkillType skill) => skill switch
    {
        SkillType.Listening => "การฟัง",
        SkillType.Speaking => "การพูด",
        SkillType.Reading => "การอ่าน",
        SkillType.Writing => "การเขียน",
        SkillType.Vocabulary => "คำศัพท์",
        SkillType.Grammar => "ไวยากรณ์",
        SkillType.Pragmatics => "ความเหมาะสมในการสื่อสาร",
        _ => skill.ToString(),
    };

    public static int ClampLimit(int? limit) =>
        Math.Clamp(limit ?? DefaultReviewLimit, 1, MaxReviewLimit);
}
