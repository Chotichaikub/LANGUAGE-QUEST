using System.Text.Json;
using LanguageQuest.Application.Content;
using LanguageQuest.Application.Quests;
using LanguageQuest.Infrastructure.Content;

namespace LanguageQuest.Infrastructure.Tests;

/// <summary>MVP2 M2.1 step evaluators: paraphrase-friendly free text, matching, sentence order, stable shuffles.</summary>
public sealed class StepEvaluatorTests
{
    private const string Seed = "A1-HOME-001|test";

    [Theory]
    [InlineData("Hi, my name is Oum. I'm from Thailand.", true)]      // accepted answer
    [InlineData("Hello! I am Ploy and I come from Chiang Mai.", true)] // paraphrase: all concepts, other words
    [InlineData("good morning, call me Ton, I'm from Korat", true)]
    [InlineData("My name is Ploy. I come from Laos.", false)]            // no greeting (and not close to an accepted answer)
    [InlineData("Hello, I'm Oum.", false)]                               // no "from"
    public void Free_text_accepts_paraphrases_that_cover_every_concept(string text, bool passed)
    {
        var (step, content) = Step("A1-HOME-001", "introduce-yourself");

        var (result, error) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, text), Seed);

        Assert.Null(error);
        Assert.Equal(passed, result!.Passed);
        Assert.InRange(result.FinalScore, 0, 100);
        Assert.True(result.FinalDimensions.ContainsKey("meaning"));
        if (passed)
        {
            Assert.Equal(content.SampleAnswer, result.SampleAnswer);
        }
        else
        {
            Assert.StartsWith("ยังขาด: ", result.FeedbackTh, StringComparison.Ordinal);
            Assert.Null(result.SampleAnswer); // the model answer is a reward for passing, not a give-away
        }
    }

    [Fact]
    public void Free_text_feedback_names_the_missing_concept_in_thai()
    {
        var (step, content) = Step("A1-HOME-001", "introduce-yourself");

        var (result, _) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, "Hello, I'm Oum."), Seed);

        Assert.Contains("บอกว่ามาจากไหน", result!.FeedbackTh, StringComparison.Ordinal);
        Assert.DoesNotContain("คำทักทาย", result.FeedbackTh, StringComparison.Ordinal); // present, so not listed
    }

    [Fact]
    public void Match_needs_every_pair_and_scores_partial_answers()
    {
        var (step, content) = Step("A1-HOME-001", "match-greetings");
        var right = StepShuffle.MatchRight(content, Seed);
        string RightFor(string pairId) => right.Single(r => r.PairId == pairId).Id;

        var all = new[] { "p1", "p2", "p3", "p4" }.Select(p => $"{p}:{RightFor(p)}").ToList();
        var (ok, _) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Matches: all), Seed);
        Assert.True(ok!.Passed);
        Assert.Equal(100, ok.FinalScore);

        var swapped = new List<string> { $"p1:{RightFor("p2")}", $"p2:{RightFor("p1")}", $"p3:{RightFor("p3")}", $"p4:{RightFor("p4")}" };
        var (half, _) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Matches: swapped), Seed);
        Assert.False(half!.Passed);
        Assert.Equal(50, half.FinalScore);

        var (_, missing) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Matches: all.Take(3).ToList()), Seed);
        Assert.NotNull(missing);
        var (_, bad) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Matches: ["p1:r9", "x", "p2:r1", "p3:r2"]), Seed);
        Assert.NotNull(bad);
    }

    [Fact]
    public void Arrange_checks_the_word_order_by_tile_ids()
    {
        var (step, content) = Step("A1-HOME-001", "arrange-intro");
        var tiles = StepShuffle.Tiles(content, Seed);
        var words = StepShuffle.Words(content.Sentence);
        var used = new HashSet<string>();
        var correct = words.Select(w => tiles.First(t => t.Text == w && used.Add(t.Id)).Id).ToList();

        var (ok, _) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Order: correct), Seed);
        Assert.True(ok!.Passed);
        Assert.Equal("Hi, my name is Sam.", ok.SampleAnswer);

        var reversed = correct.AsEnumerable().Reverse().ToList();
        var (wrong, _) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Order: reversed), Seed);
        Assert.False(wrong!.Passed);
        Assert.NotNull(wrong.FeedbackTh);

        var (_, invalid) = content.Evaluate(step.StoredType, new SubmitStepRequest(null, null, null, Order: correct.Take(2).ToList()), Seed);
        Assert.NotNull(invalid);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(12)]
    public void Shuffles_are_deterministic_complete_and_never_the_answer_order(int n)
    {
        foreach (var seed in new[] { "A1-HOME-001|3", "A1-HOME-001|4", "A1-CITY-001|9", "x" })
        {
            var first = StepShuffle.Permutation(n, seed);
            Assert.Equal(first, StepShuffle.Permutation(n, seed));
            Assert.Equal(Enumerable.Range(0, n), first.Order());
            Assert.NotEqual(Enumerable.Range(0, n), first);
        }
    }

    [Fact]
    public void Tile_ids_follow_position_so_they_do_not_reveal_the_answer()
    {
        var (_, content) = Step("A1-HOME-003", "arrange-routine");

        var tiles = StepShuffle.Tiles(content, Seed);

        Assert.Equal(Enumerable.Range(1, tiles.Count).Select(i => "t" + i), tiles.Select(t => t.Id));
        Assert.NotEqual(StepShuffle.Words(content.Sentence), tiles.Select(t => t.Text));
    }

    private static (ContentStep Step, QuestStepContent Content) Step(string questCode, string stepId)
    {
        var root = ContentImporter.DefaultPath(AppContext.BaseDirectory);
        var (files, errors) = ContentImporter.ReadFiles(root);
        Assert.Empty(errors);
        var element = files.Single(f => f.File.QuestCode == questCode).File.Steps
            .Single(s => s.GetProperty("id").GetString() == stepId);
        var step = ContentStepTypes.Read(element)!;
        return (step, step.Content!);
    }
}
