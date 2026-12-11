using System.Globalization;
using LanguageQuest.Application.Ai;

namespace LanguageQuest.Application.Quests;

/// <summary>Checks one step type (MVP2 M2.1: one evaluator per type, registered in <see cref="StepEvaluators"/>).</summary>
public interface IStepEvaluator
{
    string StepType { get; }

    (StepEvaluation? Result, string? ValidationError) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed);
}

/// <summary>Registry of step evaluators. Adding a step type = adding an evaluator here (and a renderer in Unity).</summary>
public static class StepEvaluators
{
    private static readonly Dictionary<string, IStepEvaluator> ByType = new IStepEvaluator[]
    {
        new CompletionEvaluator("Dialogue"),
        new CompletionEvaluator("Vocabulary"),
        new ChoiceEvaluator("MultipleChoice"),
        new ChoiceEvaluator("Listening"),
        new FreeTextEvaluator("Speaking"),
        new FreeTextEvaluator("Writing"),
        new MatchEvaluator(),
        new ArrangeEvaluator(),
        new RolePlayEvaluator(),
    }.ToDictionary(e => e.StepType, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> SupportedTypes => ByType.Keys;

    public static IStepEvaluator? For(string stepType) => ByType.GetValueOrDefault(stepType ?? string.Empty);

    internal static Dictionary<string, int> Dims(params (string Name, int Score)[] items) =>
        items.ToDictionary(i => i.Name, i => Math.Clamp(i.Score, 0, 100), StringComparer.Ordinal);
}

/// <summary>Dialogue / Vocabulary: the player finished the step.</summary>
internal sealed class CompletionEvaluator(string stepType) : IStepEvaluator
{
    public string StepType => stepType;

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed) =>
        request.Completed is true
            ? (new StepEvaluation(true, "เยี่ยม! ไปขั้นต่อไปกัน", null, 100, StepEvaluators.Dims(("taskCompletion", 100))), null)
            : (null, "completed must be true for this step.");
}

/// <summary>MultipleChoice (ReadAndAnswer) / Listening (ListenAndSelect): one correct option.</summary>
internal sealed class ChoiceEvaluator(string stepType) : IStepEvaluator
{
    public string StepType => stepType;

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed)
    {
        var chosen = request.OptionId?.Trim();
        if (string.IsNullOrEmpty(chosen) || (content.Options ?? []).All(o => o.Id != chosen))
        {
            return (null, "optionId must be one of the step's options.");
        }

        var dimension = stepType == "Listening" ? "listening" : "reading";
        bool correct = string.Equals(chosen, content.CorrectOptionId, StringComparison.Ordinal);
        int score = correct ? 100 : 0;
        return (new StepEvaluation(
            correct,
            correct ? "ถูกต้อง!" : string.IsNullOrWhiteSpace(content.HintTh) ? "ยังไม่ถูก ลองอีกครั้ง" : "ยังไม่ถูก: " + content.HintTh,
            null,
            score,
            StepEvaluators.Dims(("taskCompletion", score), (dimension, score))), null);
    }
}

/// <summary>
/// Speaking (text fallback) / Writing (SpeakResponse / WriteResponse). Rubric, not exact strings (MVP2 §3/§6):
/// passes when every required concept is present (any of its alternatives, whole words) or when the answer is
/// very close to an accepted answer (word overlap ≥ <see cref="SimilarityPass"/>). Dimensions per concept tag.
/// Pronunciation is never scored here: this is text.
/// </summary>
public sealed class FreeTextEvaluator(string stepType) : IStepEvaluator
{
    public const double SimilarityPass = 0.8;

    public string StepType => stepType;

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed)
    {
        if (stepType == "Speaking" && !content.AllowTextFallback)
        {
            return (null, "This speaking step needs voice input, which is not available.");
        }

        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > QuestStepContent.MaxAnswerLength)
        {
            return (null, $"text is required (1-{QuestStepContent.MaxAnswerLength} characters).");
        }

        var result = Score(content, text);
        string feedback = result.Passed
            ? "ยอดเยี่ยม! สื่อสารได้ครบถ้วน"
            : "ยังขาด: " + string.Join(", ", result.Missing.Select(c => c.LabelTh + " (" + c.Any[0] + ")"));
        if (!result.Passed && !string.IsNullOrWhiteSpace(content.HintTh)) feedback += "\nคำใบ้: " + content.HintTh;
        return (new StepEvaluation(result.Passed, feedback, result.Passed ? content.SampleAnswer : null, result.Score, result.Dimensions), null);
    }

    public sealed record Scored(bool Passed, int Score, IReadOnlyDictionary<string, int> Dimensions, IReadOnlyList<QuestStepContent.Concept> Missing);

    /// <summary>Rubric score of <paramref name="text"/> (also used by the content validator to check sample answers).</summary>
    public static Scored Score(QuestStepContent content, string text)
    {
        var concepts = Concepts(content);
        var normalized = QuestStepContent.Normalize(text);
        var missing = concepts.Where(c => !c.Any.Any(a => QuestStepContent.ContainsPhrase(normalized, QuestStepContent.Normalize(a)))).ToList();
        double conceptRatio = concepts.Count == 0 ? 0 : (double)(concepts.Count - missing.Count) / concepts.Count;
        double similarity = (content.AcceptedAnswers ?? []).Select(a => ScenarioMatcher.Similarity(text, a)).DefaultIfEmpty(0).Max();

        bool passed = (concepts.Count > 0 && missing.Count == 0) || similarity >= SimilarityPass;
        int score = (int)Math.Round(100 * Math.Max(conceptRatio, similarity), MidpointRounding.AwayFromZero);

        var dims = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var group in concepts.GroupBy(c => string.IsNullOrWhiteSpace(c.Dimension) ? "taskCompletion" : c.Dimension!))
        {
            int total = group.Count();
            int present = group.Count(c => !missing.Contains(c));
            dims[group.Key] = (int)Math.Round(100.0 * present / total, MidpointRounding.AwayFromZero);
        }

        if (similarity >= SimilarityPass)
        {
            // A near-identical accepted answer completes the task even if a listed alternative is not used.
            foreach (var key in dims.Keys.ToList()) dims[key] = Math.Max(dims[key], (int)Math.Round(100 * similarity));
        }

        if (!dims.ContainsKey("taskCompletion")) dims["taskCompletion"] = passed ? 100 : score;
        if ((content.AcceptedAnswers ?? []).Count > 0) dims["meaning"] = (int)Math.Round(100 * similarity, MidpointRounding.AwayFromZero);
        return new Scored(passed, Math.Clamp(score, 0, 100), dims, missing);
    }

    /// <summary>Required concepts, or the MVP1 expected phrases as single-alternative concepts.</summary>
    public static IReadOnlyList<QuestStepContent.Concept> Concepts(QuestStepContent content) =>
        content.RequiredConcepts is { Count: > 0 } concepts
            ? concepts
            : [.. (content.ExpectedPhrases ?? []).Select(p => new QuestStepContent.Concept(p, [p]))];
}

/// <summary>
/// RolePlay (M2.5): scored turn by turn in the conversation API; the step itself is submitted with the finished
/// conversation and summarized by the quest service (<see cref="Ai.RolePlayRules.Summarize"/>).
/// </summary>
internal sealed class RolePlayEvaluator : IStepEvaluator
{
    public string StepType => "RolePlay";

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed) =>
        (null, "conversationId of a finished conversation is required (POST /api/v1/ai/conversations).");
}

/// <summary>MatchVocabulary: every left item matched with its meaning ("leftId:rightId").</summary>
internal sealed class MatchEvaluator : IStepEvaluator
{
    public string StepType => "MatchVocabulary";

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed)
    {
        var pairs = content.Pairs ?? [];
        var rightToPair = StepShuffle.MatchRight(content, shuffleSeed).ToDictionary(r => r.Id, r => r.PairId, StringComparer.Ordinal);
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in request.Matches ?? [])
        {
            var parts = (item ?? string.Empty).Split(':');
            if (parts.Length != 2 || pairs.All(p => p.Id != parts[0]) || !rightToPair.ContainsKey(parts[1]) || !given.TryAdd(parts[0], parts[1]))
            {
                return (null, "matches must be distinct \"leftId:rightId\" items of this step.");
            }
        }

        if (given.Count != pairs.Count) return (null, $"match all {pairs.Count} items.");

        int correct = given.Count(g => rightToPair[g.Value] == g.Key);
        int score = pairs.Count == 0 ? 0 : (int)Math.Round(100.0 * correct / pairs.Count, MidpointRounding.AwayFromZero);
        bool passed = correct == pairs.Count;
        var feedback = passed ? "ถูกต้องทุกคู่!" : $"ถูก {correct} จาก {pairs.Count} คู่ ลองอีกครั้ง";
        return (new StepEvaluation(passed, feedback, null, score, StepEvaluators.Dims(("taskCompletion", score), ("vocabulary", score))), null);
    }
}

/// <summary>ArrangeSentence: tile ids in order must rebuild the sentence (or an accepted word order).</summary>
internal sealed class ArrangeEvaluator : IStepEvaluator
{
    public string StepType => "ArrangeSentence";

    public (StepEvaluation?, string?) Evaluate(QuestStepContent content, SubmitStepRequest request, string shuffleSeed)
    {
        var tiles = StepShuffle.Tiles(content, shuffleSeed).ToDictionary(t => t.Id, t => t.Text, StringComparer.Ordinal);
        var order = request.Order ?? [];
        if (order.Count != tiles.Count || order.Distinct(StringComparer.Ordinal).Count() != tiles.Count || order.Any(o => !tiles.ContainsKey(o)))
        {
            return (null, $"order must list each of the {tiles.Count} tiles once.");
        }

        var built = string.Join(' ', order.Select(o => tiles[o]));
        var targets = new[] { content.Sentence ?? string.Empty }.Concat(content.AcceptedOrders ?? []).Select(QuestStepContent.Normalize).ToList();
        var normalized = QuestStepContent.Normalize(built);
        bool passed = targets.Contains(normalized, StringComparer.Ordinal);

        var expected = StepShuffle.Words(content.Sentence);
        int inPlace = order.Select((o, i) => i < expected.Count && tiles[o] == expected[i]).Count(x => x);
        int score = passed ? 100 : (int)Math.Round(100.0 * inPlace / Math.Max(1, expected.Count), MidpointRounding.AwayFromZero);
        var feedback = passed ? "เรียงประโยคถูกต้อง!" : "ลำดับคำยังไม่ถูก" + (string.IsNullOrWhiteSpace(content.HintTh) ? "" : ": " + content.HintTh);
        return (new StepEvaluation(passed, feedback, passed ? content.Sentence : null, score, StepEvaluators.Dims(("taskCompletion", score), ("grammar", score))), null);
    }
}

/// <summary>
/// Deterministic shuffles for MatchVocabulary and ArrangeSentence: the same seed (quest code + step) gives the
/// same order on every request, so the server can map the opaque ids back without storing anything.
/// Ids follow the shuffled position, so they never reveal the answer.
/// </summary>
public static class StepShuffle
{
    public sealed record RightItem(string Id, string Text, string PairId);

    public sealed record Tile(string Id, string Text);

    public static IReadOnlyList<RightItem> MatchRight(QuestStepContent content, string seed)
    {
        var pairs = content.Pairs ?? [];
        var order = Permutation(pairs.Count, "match|" + seed);
        return [.. order.Select((pairIndex, position) => new RightItem("r" + (position + 1).ToString(CultureInfo.InvariantCulture), pairs[pairIndex].Right, pairs[pairIndex].Id))];
    }

    public static IReadOnlyList<Tile> Tiles(QuestStepContent content, string seed)
    {
        var words = Words(content.Sentence);
        var order = Permutation(words.Count, "tiles|" + seed);
        return [.. order.Select((wordIndex, position) => new Tile("t" + (position + 1).ToString(CultureInfo.InvariantCulture), words[wordIndex]))];
    }

    /// <summary>Words of a sentence as shown on tiles (punctuation stays attached, e.g. "please?").</summary>
    public static IReadOnlyList<string> Words(string? sentence) =>
        (sentence ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Seeded Fisher–Yates; never returns the identity order when n &gt; 1 (rotated instead).</summary>
    public static int[] Permutation(int n, string seed)
    {
        var result = Enumerable.Range(0, n).ToArray();
        uint state = Fnv1a(seed);
        for (int i = n - 1; i > 0; i--)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            int j = (int)(state % (uint)(i + 1));
            (result[i], result[j]) = (result[j], result[i]);
        }

        if (n > 1 && result.Select((v, i) => v == i).All(x => x))
        {
            result = [.. result.Skip(1), result[0]];
        }

        return result;
    }

    private static uint Fnv1a(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return hash == 0 ? 1u : hash;
    }
}
