using System.Text;
using LanguageQuest.Application.Dialogues;

namespace LanguageQuest.Application.Ai;

/// <summary>One NPC turn of a free-talk conversation, decided from the data-driven dialogue graph.</summary>
/// <param name="NpcLine">The NPC line the player was answering (empty at the start).</param>
/// <param name="Choice">The expected reply the player's message matched, or null.</param>
public sealed record ScenarioTurn(
    string Reply,
    string? ReplyTh,
    string NodeId,
    bool Ended,
    bool Understood,
    string NpcLine,
    DialogueContent.Choice? Choice,
    string? HintTh,
    IReadOnlyList<string> Suggestions,
    IReadOnlyList<string> ExpectedReplies);

/// <summary>
/// Offline "free talk" (Phase 7): the player types anything; the message is compared with the expected replies
/// of the current dialogue node (word overlap, contractions expanded) and the conversation moves along the same
/// graph as the guided dialogue. Deterministic, no network, no cost. It is also the fallback when a real AI
/// provider fails, and it is always what decides where the conversation goes (the scenario constraint).
/// </summary>
public static class ScenarioMatcher
{
    /// <summary>Minimum similarity (0..1) for a message to count as one of the expected replies.</summary>
    public const double MatchThreshold = 0.5;

    public const string NotUnderstoodPrefix = "Sorry, I didn't catch that. ";
    public const string NotUnderstoodPrefixTh = "ขอโทษนะ ไม่ค่อยเข้าใจ ";

    private static readonly Dictionary<string, string> Contractions = new(StringComparer.Ordinal)
    {
        ["i'm"] = "i am", ["i'd"] = "i would", ["i'll"] = "i will", ["i've"] = "i have",
        ["you're"] = "you are", ["it's"] = "it is", ["that's"] = "that is", ["what's"] = "what is",
        ["where's"] = "where is", ["can't"] = "can not", ["cannot"] = "can not", ["don't"] = "do not",
        ["doesn't"] = "does not", ["isn't"] = "is not", ["we're"] = "we are", ["they're"] = "they are",
        ["let's"] = "let us",
    };

    /// <summary>Lower-case words; punctuation removed, contractions expanded ("I'm" → "i am"). Thai letters are kept.</summary>
    public static IReadOnlyList<string> Tokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        var sb = new StringBuilder(text.Length);
        foreach (var raw in text.Trim().ToLowerInvariant())
        {
            var c = raw is '’' or '‘' ? '\'' : raw;
            sb.Append(char.IsLetterOrDigit(c) || c == '\'' ? c : ' ');
        }

        var tokens = new List<string>();
        foreach (var word in sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = word.Trim('\'');
            if (w.Length == 0) continue;
            if (Contractions.TryGetValue(w, out var expanded)) tokens.AddRange(expanded.Split(' '));
            else tokens.Add(w.Replace("'", string.Empty, StringComparison.Ordinal));
        }

        return tokens;
    }

    /// <summary>Dice coefficient of the two word sets: 1 = same words, 0 = nothing in common.</summary>
    public static double Similarity(string? a, string? b)
    {
        var x = Tokens(a).ToHashSet(StringComparer.Ordinal);
        var y = Tokens(b).ToHashSet(StringComparer.Ordinal);
        if (x.Count == 0 || y.Count == 0) return 0;
        int common = x.Count(y.Contains);
        return 2.0 * common / (x.Count + y.Count);
    }

    /// <summary>Best matching expected reply of the node (ties: better quality, then content order), or null below the threshold.</summary>
    public static (DialogueContent.Choice? Choice, double Score) BestChoice(DialogueContent.Node node, string? message)
    {
        ArgumentNullException.ThrowIfNull(node);
        DialogueContent.Choice? best = null;
        double bestScore = 0;
        foreach (var choice in node.Choices ?? [])
        {
            var score = Similarity(message, choice.Text);
            if (score > bestScore + 1e-9 || (Math.Abs(score - bestScore) <= 1e-9 && best is not null && Rank(choice.Quality) < Rank(best.Quality)))
            {
                best = choice;
                bestScore = score;
            }
        }

        return bestScore >= MatchThreshold ? (best, bestScore) : (null, bestScore);
    }

    /// <summary>The NPC's opening line(s).</summary>
    public static ScenarioTurn Start(DialogueContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Advance(content, content.StartNodeId, string.Empty, understood: true, choice: null);
    }

    /// <summary>The NPC's answer to <paramref name="message"/> at node <paramref name="nodeId"/>; null if the node does not exist.</summary>
    public static ScenarioTurn? Answer(DialogueContent content, string nodeId, string? message)
    {
        ArgumentNullException.ThrowIfNull(content);
        var node = content.Nodes.FirstOrDefault(n => string.Equals(n.Id, nodeId, StringComparison.Ordinal));
        if (node is null) return null;

        if (node.Choices is not { Count: > 0 })
        {
            // Nothing to answer here (end of the conversation): say the line again.
            return Advance(content, node.Id, node.Text, understood: false, choice: null);
        }

        var (choice, _) = BestChoice(node, message);
        if (choice is null)
        {
            return new ScenarioTurn(
                NotUnderstoodPrefix + node.Text,
                NotUnderstoodPrefixTh + (node.TranslationTh ?? string.Empty),
                node.Id,
                Ended: false,
                Understood: false,
                NpcLine: node.Text,
                Choice: null,
                HintTh: node.HintTh,
                Suggestions: Suggest(node),
                ExpectedReplies: Expected(node));
        }

        return Advance(content, choice.Next, node.Text, understood: true, choice) with { ExpectedReplies = Expected(node) };
    }

    private static ScenarioTurn Advance(DialogueContent content, string fromNodeId, string npcLine, bool understood, DialogueContent.Choice? choice)
    {
        var byId = content.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var lines = new List<string>();
        var linesTh = new List<string>();
        var node = byId[fromNodeId];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            lines.Add(node.Text);
            if (!string.IsNullOrWhiteSpace(node.TranslationTh)) linesTh.Add(node.TranslationTh);
            if (node.Next is null || !seen.Add(node.Id)) break; // has choices, or is the end
            node = byId[node.Next];
        }

        bool ended = node.End || node.Choices is not { Count: > 0 };
        return new ScenarioTurn(
            string.Join(" ", lines),
            linesTh.Count == 0 ? null : string.Join(" ", linesTh),
            node.Id,
            ended,
            understood,
            npcLine,
            choice,
            ended ? null : node.HintTh,
            ended ? [] : Suggest(node),
            ended ? [] : Expected(node));
    }

    private static IReadOnlyList<string> Suggest(DialogueContent.Node node) =>
        [.. (node.Choices ?? []).Where(c => c.Quality == "best").Select(c => c.Text)];

    private static IReadOnlyList<string> Expected(DialogueContent.Node node) =>
        [.. (node.Choices ?? []).Select(c => c.Text)];

    private static int Rank(string? quality) => quality switch { "best" => 0, "ok" => 1, _ => 2 };
}
