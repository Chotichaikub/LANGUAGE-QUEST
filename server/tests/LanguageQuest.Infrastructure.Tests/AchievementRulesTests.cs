using LanguageQuest.Application.Achievements;
using LanguageQuest.Domain.Achievements;
using LanguageQuest.Infrastructure.Persistence.Seed;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class AchievementRulesTests
{
    private static readonly PlayerCounts Counts = new(QuestsCompleted: 1, PlayerLevel: 2, WordsLearned: 5, WordsMastered: 0, ReviewsAnswered: 9, FreeTalksCompleted: 3);

    [Theory]
    [InlineData("QuestsCompleted", 1)]
    [InlineData("PlayerLevel", 2)]
    [InlineData("WordsLearned", 5)]
    [InlineData("WordsMastered", 0)]
    [InlineData("ReviewsAnswered", 9)]
    [InlineData("FreeTalksCompleted", 3)]
    [InlineData("Unknown", 0)]
    public void Every_criterion_has_a_count(string criterion, int expected) =>
        Assert.Equal(expected, AchievementRules.CountFor(criterion, Counts));

    [Fact]
    public void Every_enum_value_is_counted()
    {
        var all = new PlayerCounts(1, 1, 1, 1, 1, 1);
        Assert.All(Enum.GetNames<AchievementCriterion>(), name => Assert.Equal(1, AchievementRules.CountFor(name, all)));
    }

    [Fact]
    public void Reached_means_count_at_least_target()
    {
        Assert.True(AchievementRules.IsReached("ReviewsAnswered", 9, Counts));
        Assert.False(AchievementRules.IsReached("ReviewsAnswered", 10, Counts));
    }

    [Fact]
    public void Seeded_achievements_have_unique_codes_and_thai_texts()
    {
        var rows = SeedData.Achievements.Select(a => (
            Code: (string)a.GetType().GetProperty("AchievementCode")!.GetValue(a)!,
            NameTh: (string)a.GetType().GetProperty("NameTh")!.GetValue(a)!,
            Target: (int)a.GetType().GetProperty("Target")!.GetValue(a)!)).ToList();
        Assert.Equal(6, rows.Count);
        Assert.Equal(rows.Count, rows.Select(r => r.Code).Distinct().Count());
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.NameTh)));
        Assert.All(rows, r => Assert.True(r.Target >= 1));
        Assert.All(rows, r => Assert.True(r.Code.Length <= Achievement.CodeMaxLength));
    }
}

public sealed class EarlyReviewTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Correct_answers_before_the_due_time_do_not_move_the_word_up()
    {
        var word = Domain.Learning.PlayerVocabulary.Introduce(Guid.NewGuid(), 1, Now);
        word.Review(correct: true, Now); // due now → box 2, next in 2 days
        Assert.Equal(2, word.Box);

        for (int i = 0; i < 5; i++) word.Review(correct: true, Now.AddMinutes(i + 1)); // early practice
        Assert.Equal(2, word.Box);
        Assert.Equal(Now.AddDays(2), word.NextReviewAt);
        Assert.Equal(6, word.CorrectCount);

        word.Review(correct: true, Now.AddDays(2)); // due again → box 3
        Assert.Equal(3, word.Box);

        word.Review(correct: false, Now.AddDays(2).AddMinutes(1)); // wrong, even early → box 1
        Assert.Equal(1, word.Box);
    }
}
