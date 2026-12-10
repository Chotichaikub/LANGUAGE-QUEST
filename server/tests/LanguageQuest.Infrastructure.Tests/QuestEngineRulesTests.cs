using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Quests;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class PlayerLevelsTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 100)]
    [InlineData(3, 250)]
    [InlineData(4, 450)]
    [InlineData(5, 700)]
    public void Exp_required_per_level(int level, long expected) => Assert.Equal(expected, PlayerLevels.ExpRequiredFor(level));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(249, 2)]
    [InlineData(250, 3)]
    [InlineData(450, 4)]
    [InlineData(long.MaxValue, PlayerLevels.MaxLevel)]
    public void Level_for_total_exp(long exp, int expected) => Assert.Equal(expected, PlayerLevels.LevelFor(exp));

    [Fact]
    public void Grant_reward_adds_exp_and_coins_and_levels_up()
    {
        var player = Player.Create(Guid.NewGuid(), Guid.NewGuid(), "Oum", DateTime.UtcNow);

        Assert.False(player.GrantReward(50, 10));
        Assert.True(player.GrantReward(80, 15));

        Assert.Equal(130, player.TotalExp);
        Assert.Equal(25, player.Coins);
        Assert.Equal(2, player.PlayerLevel);
        Assert.Throws<ArgumentOutOfRangeException>(() => player.GrantReward(-1, 0));
    }
}

public sealed class PlayerQuestTests
{
    [Fact]
    public void Steps_advance_on_pass_and_count_mistakes_on_fail()
    {
        var pq = PlayerQuest.Start(Guid.NewGuid(), 5, DateTime.UtcNow);
        Assert.Equal(QuestStatus.InProgress, pq.Status);
        Assert.Equal(1, pq.CurrentStepOrder);

        pq.RecordAttempt(1, passed: true);
        pq.RecordAttempt(2, passed: false);
        pq.RecordAttempt(2, passed: true);

        Assert.Equal(3, pq.CurrentStepOrder);
        Assert.Equal(1, pq.MistakeCount);
        Assert.False(pq.AllStepsPassed(4));
        Assert.True(pq.AllStepsPassed(2));
        Assert.Throws<InvalidOperationException>(() => pq.RecordAttempt(1, true));
    }

    [Fact]
    public void Completed_quest_cannot_change()
    {
        var pq = PlayerQuest.Start(Guid.NewGuid(), 5, DateTime.UtcNow);
        pq.Complete(90, DateTime.UtcNow);

        Assert.Equal(QuestStatus.Completed, pq.Status);
        Assert.Equal(90, pq.Score);
        Assert.Throws<InvalidOperationException>(() => pq.Complete(90, DateTime.UtcNow));
        Assert.Throws<InvalidOperationException>(() => pq.RecordAttempt(1, true));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(2, 80)]
    [InlineData(10, 0)]
    [InlineData(15, 0)]
    public void Score_is_100_minus_10_per_mistake(int mistakes, int expected) => Assert.Equal(expected, QuestScoring.Score(mistakes));
}

public sealed class QuestStepContentTests
{
    private const string MultipleChoice =
        """{"question":"How do you order politely?","options":[{"id":"a","text":"Give me latte."},{"id":"b","text":"Can I have a small latte, please?"}],"correctOptionId":"b","hintTh":"ใช้ please"}""";

    private const string Speaking =
        """{"prompt":"Order a large coffee to go.","expectedPhrases":["large coffee","to go","please"],"sampleAnswer":"Can I have a large coffee to go, please?","allowTextFallback":true}""";

    [Fact]
    public void Client_view_never_contains_answers()
    {
        var mc = QuestStepContent.Parse(MultipleChoice)!.ToClient(3, "MultipleChoice", "Choose");
        var speak = QuestStepContent.Parse(Speaking)!.ToClient(4, "Speaking", "Say it");

        Assert.Equal(new[] { "a", "b" }, mc.Options.Select(o => o.Id));
        Assert.Equal("ใช้ please", mc.HintTh);
        Assert.Equal("Order a large coffee to go.", speak.Prompt);
        Assert.True(speak.AllowTextFallback);
        // QuestStepDto has no field for correct answers / expected phrases / sample answers at all.
        Assert.DoesNotContain(typeof(QuestStepDto).GetProperties(), p =>
            p.Name.Contains("Correct", StringComparison.Ordinal) || p.Name.Contains("Expected", StringComparison.Ordinal) || p.Name.Contains("Sample", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("b", true)]
    [InlineData("a", false)]
    public void Multiple_choice_is_checked_on_the_server(string option, bool passed)
    {
        var (result, error) = QuestStepContent.Parse(MultipleChoice)!.Evaluate("MultipleChoice", new SubmitStepRequest(null, option, null));

        Assert.Null(error);
        Assert.Equal(passed, result!.Passed);
        if (!passed)
        {
            Assert.Contains("ใช้ please", result.FeedbackTh, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("z")]
    public void Unknown_option_is_a_validation_error(string? option)
    {
        var (result, error) = QuestStepContent.Parse(MultipleChoice)!.Evaluate("MultipleChoice", new SubmitStepRequest(null, option, null));

        Assert.Null(result);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("Can I have a large coffee to go, please?", true)]
    [InlineData("LARGE COFFEE... to go -- please!!", true)]
    [InlineData("A large coffee to go.", false)]          // no please
    [InlineData("Large coffee togo please", false)]       // "togo" is not "to go"
    [InlineData("Can I have a large coffee, please?", false)]
    public void Speaking_text_fallback_needs_all_expected_phrases(string text, bool passed)
    {
        var (result, error) = QuestStepContent.Parse(Speaking)!.Evaluate("Speaking", new SubmitStepRequest(null, null, text));

        Assert.Null(error);
        Assert.Equal(passed, result!.Passed);
        Assert.Equal(passed ? "Can I have a large coffee to go, please?" : null, result.SampleAnswer);
        if (!passed)
        {
            Assert.StartsWith("ยังขาด: ", result.FeedbackTh, StringComparison.Ordinal); // MVP1 expectedPhrases still work as single-alternative concepts
        }
    }

    [Fact]
    public void Speaking_without_text_or_with_too_long_text_is_invalid()
    {
        var content = QuestStepContent.Parse(Speaking)!;
        Assert.NotNull(content.Evaluate("Speaking", new SubmitStepRequest(null, null, "  ")).ValidationError);
        Assert.NotNull(content.Evaluate("Speaking", new SubmitStepRequest(null, null, new string('a', 301))).ValidationError);
    }

    [Theory]
    [InlineData("Dialogue")]
    [InlineData("Vocabulary")]
    public void Learning_steps_pass_when_completed(string type)
    {
        var content = QuestStepContent.Parse("{}")!;
        Assert.True(content.Evaluate(type, new SubmitStepRequest(true, null, null)).Result!.Passed);
        Assert.NotNull(content.Evaluate(type, new SubmitStepRequest(null, null, null)).ValidationError);
    }

    [Fact]
    public void Invalid_json_and_unsupported_types_are_reported()
    {
        Assert.Null(QuestStepContent.Parse("not json"));
        Assert.NotNull(QuestStepContent.Parse("{}")!.Evaluate("Listening", new SubmitStepRequest(true, null, null)).ValidationError);
    }
}
