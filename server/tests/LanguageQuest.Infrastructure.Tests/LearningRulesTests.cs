using LanguageQuest.Application.Learning;
using LanguageQuest.Domain.Learning;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class SpacedRepetitionTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, true, 2)]
    [InlineData(4, true, 5)]
    [InlineData(5, true, 5)]
    [InlineData(5, false, 1)]
    [InlineData(3, false, 1)]
    public void Leitner_boxes(int box, bool correct, int expected) => Assert.Equal(expected, SpacedRepetition.NextBox(box, correct));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    [InlineData(5, 16)]
    public void Intervals_double_per_box(int box, int days) => Assert.Equal(TimeSpan.FromDays(days), SpacedRepetition.Interval(box));

    [Fact]
    public void New_word_is_due_now_and_reviews_move_it_through_the_boxes()
    {
        var word = PlayerVocabulary.Introduce(Guid.NewGuid(), 1, Now);
        Assert.Equal((1, 0, Now), (word.Box, word.MasteryScore, word.NextReviewAt));

        word.Review(correct: true, Now);
        Assert.Equal((2, 25, Now.AddDays(2)), (word.Box, word.MasteryScore, word.NextReviewAt));

        // Each review when it is due (early reviews do not promote: see EarlyReviewTests).
        word.Review(correct: true, Now.AddDays(2));  // box 3, next +4
        word.Review(correct: true, Now.AddDays(6));  // box 4, next +8
        word.Review(correct: true, Now.AddDays(14)); // box 5, next +16
        Assert.Equal((5, 100, Now.AddDays(30)), (word.Box, word.MasteryScore, word.NextReviewAt));

        word.Review(correct: false, Now.AddDays(14));
        Assert.Equal((1, 0, Now.AddDays(15)), (word.Box, word.MasteryScore, word.NextReviewAt));
        Assert.Equal((4, 1), (word.CorrectCount, word.IncorrectCount));
        Assert.Equal(Now.AddDays(14), word.LastReviewedAt);
    }

    [Fact]
    public void Mistake_answers_are_trimmed_and_capped()
    {
        var mistake = PlayerMistake.Create(Guid.NewGuid(), MistakeType.Grammar, SkillType.Writing, LearningSource.Quest,
            5, 3, null, "  " + new string('x', 400) + "  ", Now);
        Assert.Equal(PlayerMistake.AnswerMaxLength, mistake.Answer!.Length);
        Assert.Null(PlayerMistake.Create(Guid.NewGuid(), MistakeType.Grammar, SkillType.Writing, LearningSource.Quest, null, null, null, " ", Now).Answer);
    }

    [Fact]
    public void Progress_score_must_be_0_to_100() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PlayerProgress.Record(Guid.NewGuid(), 1, SkillType.Reading, 101, LearningSource.Quest, Now));
}

public sealed class LearningRulesTests
{
    [Theory]
    [InlineData("Dialogue", new[] { SkillType.Listening, SkillType.Reading })]
    [InlineData("Vocabulary", new[] { SkillType.GrammarVocabulary })]
    [InlineData("MultipleChoice", new[] { SkillType.GrammarVocabulary })]
    [InlineData("Speaking", new[] { SkillType.Speaking })]
    [InlineData("Writing", new[] { SkillType.Writing })]
    [InlineData("Unknown", new SkillType[0])]
    public void Step_types_train_skills(string stepType, SkillType[] expected) =>
        Assert.Equal(expected, LearningRules.SkillsFor(stepType));

    [Theory]
    [InlineData("MultipleChoice", "Politeness", MistakeType.Politeness)]
    [InlineData("MultipleChoice", null, MistakeType.Grammar)]
    [InlineData("MultipleChoice", "nonsense", MistakeType.Grammar)]
    [InlineData("Speaking", null, MistakeType.Vocabulary)]
    [InlineData("Listening", null, MistakeType.Comprehension)]
    [InlineData("Speaking", "grammar", MistakeType.Grammar)]
    public void Mistake_type_from_content_or_step(string stepType, string? fromContent, MistakeType expected) =>
        Assert.Equal(expected, LearningRules.MistakeFor(stepType, fromContent));

    [Fact]
    public void Average_rounds_and_handles_no_data()
    {
        Assert.Equal(0, LearningRules.AverageScore([]));
        Assert.Equal(67, LearningRules.AverageScore([100, 0, 100]));
    }

    [Fact]
    public void Weakest_skills_first_and_skills_without_data_last()
    {
        var ordered = LearningRules.WeakestFirst(
        [
            new SkillProgressDto("Listening", 0, 0),
            new SkillProgressDto("Speaking", 90, 3),
            new SkillProgressDto("GrammarVocabulary", 40, 5),
            new SkillProgressDto("Reading", 40, 2),
        ]);

        Assert.Equal(new[] { "Reading", "GrammarVocabulary", "Speaking", "Listening" }, ordered.Select(s => s.Skill));
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData(0, 1)]
    [InlineData(500, 30)]
    public void Review_limit_is_clamped(int? limit, int expected) => Assert.Equal(expected, LearningRules.ClampLimit(limit));
}
