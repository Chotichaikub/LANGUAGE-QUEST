using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;

namespace LanguageQuest.Client.Tests;

public sealed class DialogueRunnerTests
{
    private static DialogueData Sample() => new()
    {
        dialogueCode = "DLG-T",
        npcName = "Mia",
        startNodeId = "q",
        nodes =
        [
            new DialogueNodeData
            {
                id = "q",
                text = "What can I get for you?",
                choices =
                [
                    new DialogueChoiceData { id = "a", text = "A latte, please.", quality = "best", feedbackTh = "ดี", next = "line" },
                    new DialogueChoiceData { id = "b", text = "Latte.", quality = "ok", feedbackTh = "พอใช้", next = "line" },
                    new DialogueChoiceData { id = "c", text = "Give me.", quality = "poor", feedbackTh = "ลองใหม่", next = "q" },
                ],
            },
            new DialogueNodeData { id = "line", text = "Coming right up.", next = "bye" },
            new DialogueNodeData { id = "bye", text = "Bye!", end = true },
        ],
    };

    [Fact]
    public void Plays_through_choice_feedback_line_and_end()
    {
        var runner = new DialogueRunner(Sample());
        Assert.Equal(DialogueRunner.Phase.NotStarted, runner.State);

        runner.Start();
        Assert.Equal(DialogueRunner.Phase.AwaitingChoice, runner.State);
        Assert.Equal("q", runner.Current.id);

        var chosen = runner.ChooseIndex(0);
        Assert.Equal("best", chosen.quality);
        Assert.Equal(DialogueRunner.Phase.ShowingFeedback, runner.State);
        Assert.False(runner.LastChoiceIsRetry);

        runner.Continue();
        Assert.Equal(DialogueRunner.Phase.AwaitingContinue, runner.State);
        Assert.Equal("line", runner.Current.id);
        Assert.Null(runner.LastChoice);

        runner.Continue();
        Assert.Equal(DialogueRunner.Phase.AtEnd, runner.State);

        runner.Continue();
        Assert.Equal(DialogueRunner.Phase.Finished, runner.State);
        Assert.Equal((1, 0, 0), (runner.BestCount, runner.OkCount, runner.PoorCount));
    }

    [Fact]
    public void Poor_answer_loops_back_to_the_same_question()
    {
        var runner = new DialogueRunner(Sample());
        runner.Start();

        runner.Choose("c");
        Assert.True(runner.LastChoiceIsRetry);
        runner.Continue();

        Assert.Equal("q", runner.Current.id);
        Assert.Equal(DialogueRunner.Phase.AwaitingChoice, runner.State);
        Assert.Equal(1, runner.PoorCount);

        runner.Choose("b");
        Assert.Equal(1, runner.OkCount);
    }

    [Fact]
    public void Wrong_calls_for_the_state_throw()
    {
        var runner = new DialogueRunner(Sample());
        Assert.Throws<InvalidOperationException>(runner.Continue);
        runner.Start();
        Assert.Throws<InvalidOperationException>(runner.Continue);
        Assert.Throws<ArgumentException>(() => runner.Choose("zzz"));
        Assert.Throws<ArgumentOutOfRangeException>(() => runner.ChooseIndex(5));
        Assert.Throws<InvalidOperationException>(runner.Start);
    }

    [Fact]
    public void Cancel_finishes_immediately()
    {
        var runner = new DialogueRunner(Sample());
        runner.Start();
        runner.Cancel();
        Assert.Equal(DialogueRunner.Phase.Finished, runner.State);
    }

    [Fact]
    public void Missing_or_broken_graphs_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new DialogueRunner(null!));
        Assert.Throws<ArgumentException>(() => new DialogueRunner(new DialogueData { startNodeId = "x", nodes = [] }));
        Assert.Throws<ArgumentException>(() => new DialogueRunner(new DialogueData
        {
            startNodeId = "missing",
            nodes = [new DialogueNodeData { id = "a", text = "Hi", end = true }],
        }));
        Assert.Throws<ArgumentException>(() => new DialogueRunner(new DialogueData
        {
            startNodeId = "a",
            nodes = [new DialogueNodeData { id = "a", text = "Hi", next = "nowhere" }],
        }));
        Assert.Throws<ArgumentException>(() => new DialogueRunner(new DialogueData
        {
            startNodeId = "a",
            nodes =
            [
                new DialogueNodeData { id = "a", text = "Hi", choices = [new DialogueChoiceData { id = "1", quality = "best", next = "zzz" }] },
            ],
        }));
    }

    [Fact]
    public void Empty_next_from_JsonUtility_means_no_next_node()
    {
        // JsonUtility reads "next": null as "" — must not be treated as a reference to a node called "".
        var runner = new DialogueRunner(new DialogueData
        {
            startNodeId = "q",
            nodes =
            [
                new DialogueNodeData
                {
                    id = "q", text = "Hi", next = string.Empty,
                    choices = [new DialogueChoiceData { id = "a", text = "Hello", quality = "best", next = "bye" }],
                },
                new DialogueNodeData { id = "bye", text = "Bye", next = string.Empty, end = true, choices = [] },
            ],
        });

        runner.Start();
        runner.Choose("a");
        runner.Continue();
        Assert.Equal(DialogueRunner.Phase.AtEnd, runner.State);
    }

    [Fact]
    public void Choice_with_empty_next_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new DialogueRunner(new DialogueData
        {
            startNodeId = "a",
            nodes =
            [
                new DialogueNodeData { id = "a", text = "Hi", choices = [new DialogueChoiceData { id = "1", quality = "best", next = string.Empty }] },
            ],
        }));
    }

    [Fact]
    public void Leaf_without_end_flag_is_treated_as_the_end()
    {
        var runner = new DialogueRunner(new DialogueData { startNodeId = "a", nodes = [new DialogueNodeData { id = "a", text = "Hi" }] });
        runner.Start();
        Assert.Equal(DialogueRunner.Phase.AtEnd, runner.State);
    }
}

public sealed class ApiJsonTests
{
    [Theory]
    [InlineData("[1,2]", "{\"items\":[1,2]}")]
    [InlineData("  [] ", "{\"items\":[]}")]
    [InlineData("{\"a\":1}", "{\"a\":1}")]
    [InlineData("", "{\"items\":[]}")]
    [InlineData(null, "{\"items\":[]}")]
    public void Wraps_top_level_arrays_only(string? body, string expected) =>
        Assert.Equal(expected, ApiJson.WrapArray(body!));
}
