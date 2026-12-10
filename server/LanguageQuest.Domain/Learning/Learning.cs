using LanguageQuest.Domain.Common;

namespace LanguageQuest.Domain.Learning;

/// <summary>The five tracked skills (handoff §6).</summary>
public enum SkillType
{
    Listening = 1,
    Speaking = 2,
    Reading = 3,
    Writing = 4,

    // MVP2 M2.3: the MVP1 combined skill "GrammarVocabulary" is split (MVP2 doc §6: mastery per skill).
    // Existing rows are migrated to Vocabulary (most of them came from vocabulary steps and reviews).
    Vocabulary = 5,
    Grammar = 6,
    Pragmatics = 7,
}

/// <summary>Kinds of mistakes recorded per player (handoff §6 Adaptive Learning).</summary>
public enum MistakeType
{
    Grammar = 1,
    Vocabulary = 2,
    Comprehension = 3,
    Politeness = 4,
}

/// <summary>Where a learning event came from.</summary>
public enum LearningSource
{
    Quest = 1,
    Review = 2,
}

/// <summary>A word or phrase in the vocabulary bank (handoff §6 Vocabulary Data, §10 Phase B).</summary>
public sealed class Vocabulary
{
    public const int WordMaxLength = 60;
    public const int PronunciationMaxLength = 80;
    public const int MeaningMaxLength = 150;
    public const int ExampleMaxLength = 200;
    public const int AudioUrlMaxLength = 300;
    public const int CategoryMaxLength = 30;

    private Vocabulary()
    {
    }

    public int VocabularyId { get; private set; }

    public int LanguageId { get; private set; }

    /// <summary>Unique per language (case-insensitive by convention: stored lower case).</summary>
    public string Word { get; private set; } = string.Empty;

    public string? Pronunciation { get; private set; }

    public string MeaningTh { get; private set; } = string.Empty;

    public string? ExampleSentence { get; private set; }

    /// <summary>Object-storage URL of a recording (handoff §10: files outside SQL Server). Null until audio exists.</summary>
    public string? AudioUrl { get; private set; }

    public CefrLevel LevelCode { get; private set; }

    public string Category { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    /// <summary>MVP2: a word taught by a quest vocabulary step (added by the content importer).</summary>
    /// <param name="vocabularyId">Not database-generated (like the seed data): the importer passes max + 1.</param>
    public static Vocabulary Create(int languageId, string word, string meaningTh, string? exampleSentence, CefrLevel level, string category, int vocabularyId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(vocabularyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(word);
        ArgumentException.ThrowIfNullOrWhiteSpace(meaningTh);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        return new Vocabulary
        {
            VocabularyId = vocabularyId,
            LanguageId = languageId,
            Word = word,
            MeaningTh = meaningTh,
            ExampleSentence = exampleSentence,
            LevelCode = level,
            Category = category,
            IsActive = true,
        };
    }
}

/// <summary>
/// A word a player has met, scheduled with a 5-box Leitner system (see <see cref="SpacedRepetition"/>).
/// </summary>
public sealed class PlayerVocabulary
{
    private PlayerVocabulary()
    {
    }

    public long PlayerVocabularyId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int VocabularyId { get; private set; }

    public Vocabulary? Vocabulary { get; private set; }

    /// <summary>Leitner box 1–5.</summary>
    public int Box { get; private set; }

    public int CorrectCount { get; private set; }

    public int IncorrectCount { get; private set; }

    /// <summary>0–100, from the box (box 1 = 0, box 5 = 100).</summary>
    public int MasteryScore { get; private set; }

    public DateTime NextReviewAt { get; private set; }

    public DateTime? LastReviewedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>First meeting with a word (e.g. a quest vocabulary step): box 1, due for review right away.</summary>
    public static PlayerVocabulary Introduce(Guid playerId, int vocabularyId, DateTime nowUtc) => new()
    {
        PlayerId = playerId,
        VocabularyId = vocabularyId,
        Box = SpacedRepetition.FirstBox,
        MasteryScore = SpacedRepetition.Mastery(SpacedRepetition.FirstBox),
        NextReviewAt = nowUtc,
        CreatedAt = nowUtc,
    };

    /// <summary>
    /// Applies a review answer. A correct answer before <see cref="NextReviewAt"/> (early practice) is counted but
    /// does not move the word up a box: only spaced, due reviews build mastery (Phase 8: no mastery farming).
    /// A wrong answer always sends the word back to box 1.
    /// </summary>
    public void Review(bool correct, DateTime nowUtc)
    {
        if (correct && nowUtc < NextReviewAt)
        {
            CorrectCount++;
            LastReviewedAt = nowUtc;
            return;
        }

        Box = SpacedRepetition.NextBox(Box, correct);
        if (correct)
        {
            CorrectCount++;
        }
        else
        {
            IncorrectCount++;
        }

        MasteryScore = SpacedRepetition.Mastery(Box);
        NextReviewAt = nowUtc + SpacedRepetition.Interval(Box);
        LastReviewedAt = nowUtc;
    }
}

/// <summary>
/// Simplified Leitner system: correct → next box, wrong → box 1. Wait before the next review:
/// box 1 = 1 day, 2 = 2, 3 = 4, 4 = 8, 5 = 16 days. Mastery = (box − 1) × 25.
/// </summary>
public static class SpacedRepetition
{
    public const int FirstBox = 1;
    public const int LastBox = 5;

    public static int NextBox(int box, bool correct) =>
        correct ? Math.Min(LastBox, Math.Max(FirstBox, box) + 1) : FirstBox;

    public static TimeSpan Interval(int box) =>
        TimeSpan.FromDays(1 << (Math.Clamp(box, FirstBox, LastBox) - 1));

    public static int Mastery(int box) => (Math.Clamp(box, FirstBox, LastBox) - 1) * 25;
}

/// <summary>A recorded mistake (handoff §6: per player and type), used to find weak areas.</summary>
public sealed class PlayerMistake
{
    public const int AnswerMaxLength = 300;

    private PlayerMistake()
    {
    }

    public long PlayerMistakeId { get; private set; }

    public Guid PlayerId { get; private set; }

    public MistakeType MistakeType { get; private set; }

    public SkillType SkillType { get; private set; }

    public LearningSource Source { get; private set; }

    public int? QuestId { get; private set; }

    public int? StepOrder { get; private set; }

    public int? VocabularyId { get; private set; }

    /// <summary>What the player answered (trimmed to <see cref="AnswerMaxLength"/>); no other personal data.</summary>
    public string? Answer { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static PlayerMistake Create(Guid playerId, MistakeType type, SkillType skill, LearningSource source,
        int? questId, int? stepOrder, int? vocabularyId, string? answer, DateTime nowUtc) => new()
    {
        PlayerId = playerId,
        MistakeType = type,
        SkillType = skill,
        Source = source,
        QuestId = questId,
        StepOrder = stepOrder,
        VocabularyId = vocabularyId,
        Answer = string.IsNullOrWhiteSpace(answer) ? null : answer.Trim()[..Math.Min(answer.Trim().Length, AnswerMaxLength)],
        CreatedAt = nowUtc,
    };
}

/// <summary>One skill measurement (handoff §10 PlayerProgress): 100 = success, 0 = failed attempt.</summary>
public sealed class PlayerProgress
{
    private PlayerProgress()
    {
    }

    public long ProgressId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int LanguageId { get; private set; }

    public SkillType SkillType { get; private set; }

    public int Score { get; private set; }

    public LearningSource Source { get; private set; }

    public DateTime RecordedAt { get; private set; }

    public static PlayerProgress Record(Guid playerId, int languageId, SkillType skill, int score, LearningSource source, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(score, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100);
        return new PlayerProgress
        {
            PlayerId = playerId,
            LanguageId = languageId,
            SkillType = skill,
            Score = score,
            Source = source,
            RecordedAt = nowUtc,
        };
    }
}
