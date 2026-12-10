using System.Text.Json;
using System.Text.Json.Serialization;

namespace LanguageQuest.Application.Dialogues;

/// <summary>
/// Shape of <c>Dialogues.ContentJson</c> (camelCase JSON):
/// <code>
/// { "startNodeId": "greet",
///   "nodes": [ { "id": "greet", "text": "...", "translationTh": "...", "hintTh": "...",
///                "choices": [ { "id": "a", "text": "...", "translationTh": "...", "quality": "best",
///                               "feedbackTh": "...", "next": "size" } ] },
///              { "id": "bye", "text": "...", "end": true } ] }
/// </code>
/// Every node has exactly one of: choices, next, end. Choice quality is best | ok | poor.
/// </summary>
public sealed class DialogueContent
{
    public const int MaxNodes = 50;
    public const int MaxChoices = 4;
    public const int MaxTextLength = 300;
    public const int MaxIdLength = 30;

    public static readonly IReadOnlyList<string> Qualities = ["best", "ok", "poor"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public string StartNodeId { get; init; } = string.Empty;

    public IReadOnlyList<Node> Nodes { get; init; } = [];

    /// <summary>Parses and validates. Returns the content, or null with the list of problems.</summary>
    public static (DialogueContent? Content, IReadOnlyList<string> Errors) Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (null, ["Content is empty."]);
        }

        DialogueContent? content;
        try
        {
            content = JsonSerializer.Deserialize<DialogueContent>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            return (null, [$"Invalid JSON: {ex.Message}"]);
        }

        if (content is null)
        {
            return (null, ["Content is null."]);
        }

        var errors = content.Validate();
        return errors.Count == 0 ? (content, errors) : (null, errors);
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        var nodes = Nodes ?? [];

        if (nodes.Count == 0)
        {
            errors.Add("At least one node is required.");
            return errors;
        }

        if (nodes.Count > MaxNodes)
        {
            errors.Add($"At most {MaxNodes} nodes are allowed.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            if (node is null)
            {
                errors.Add("Nodes must not contain null.");
                continue;
            }

            if (!IsValidId(node.Id))
            {
                errors.Add($"Node id '{node.Id}' is missing or invalid (1-{MaxIdLength} chars: letters, digits, '-', '_').");
            }
            else if (!ids.Add(node.Id))
            {
                errors.Add($"Duplicate node id '{node.Id}'.");
            }
        }

        if (!ids.Contains(StartNodeId ?? string.Empty))
        {
            errors.Add($"startNodeId '{StartNodeId}' does not match any node.");
        }

        foreach (var node in nodes.Where(n => n is not null))
        {
            var where = $"Node '{node.Id}'";
            CheckText(errors, where + " text", node.Text, required: true);
            CheckText(errors, where + " translationTh", node.TranslationTh, required: false);
            CheckText(errors, where + " hintTh", node.HintTh, required: false);

            var choices = node.Choices ?? [];
            int kinds = (choices.Count > 0 ? 1 : 0) + (node.Next is not null ? 1 : 0) + (node.End ? 1 : 0);
            if (kinds != 1)
            {
                errors.Add($"{where} must have exactly one of: choices, next, end.");
            }

            if (node.Next is not null && !ids.Contains(node.Next))
            {
                errors.Add($"{where} next '{node.Next}' does not match any node.");
            }

            if (choices.Count > MaxChoices)
            {
                errors.Add($"{where} has more than {MaxChoices} choices.");
            }

            var choiceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var choice in choices)
            {
                if (choice is null)
                {
                    errors.Add($"{where} choices must not contain null.");
                    continue;
                }

                var cWhere = $"{where} choice '{choice.Id}'";
                if (!IsValidId(choice.Id) || !choiceIds.Add(choice.Id))
                {
                    errors.Add($"{cWhere} id is missing, invalid or duplicated.");
                }

                CheckText(errors, cWhere + " text", choice.Text, required: true);
                CheckText(errors, cWhere + " translationTh", choice.TranslationTh, required: false);
                CheckText(errors, cWhere + " feedbackTh", choice.FeedbackTh, required: false);
                if (!Qualities.Contains(choice.Quality ?? string.Empty))
                {
                    errors.Add($"{cWhere} quality must be one of: {string.Join(", ", Qualities)}.");
                }

                if (!ids.Contains(choice.Next ?? string.Empty))
                {
                    errors.Add($"{cWhere} next '{choice.Next}' does not match any node.");
                }
            }

            if (choices.Count > 0 && !choices.Any(c => c is not null && c.Quality == "best"))
            {
                errors.Add($"{where} needs at least one choice with quality 'best'.");
            }
        }

        if (errors.Count == 0 && !EndIsReachable())
        {
            errors.Add("No end node is reachable from the start node.");
        }

        return errors;
    }

    private bool EndIsReachable()
    {
        var byId = Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>([StartNodeId]);
        while (queue.Count > 0)
        {
            var node = byId[queue.Dequeue()];
            if (!seen.Add(node.Id))
            {
                continue;
            }

            if (node.End)
            {
                return true;
            }

            if (node.Next is not null)
            {
                queue.Enqueue(node.Next);
            }

            foreach (var choice in node.Choices ?? [])
            {
                queue.Enqueue(choice.Next);
            }
        }

        return false;
    }

    private static bool IsValidId(string? id) =>
        !string.IsNullOrEmpty(id)
        && id.Length <= MaxIdLength
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static void CheckText(List<string> errors, string what, string? value, bool required)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                errors.Add($"{what} is required.");
            }

            return;
        }

        if (value.Length > MaxTextLength)
        {
            errors.Add($"{what} is longer than {MaxTextLength} characters.");
        }
    }

    public sealed class Node
    {
        public string Id { get; init; } = string.Empty;

        public string Text { get; init; } = string.Empty;

        public string? TranslationTh { get; init; }

        public string? HintTh { get; init; }

        public string? Next { get; init; }

        public bool End { get; init; }

        public IReadOnlyList<Choice>? Choices { get; init; }
    }

    public sealed class Choice
    {
        public string Id { get; init; } = string.Empty;

        public string Text { get; init; } = string.Empty;

        public string? TranslationTh { get; init; }

        public string Quality { get; init; } = string.Empty;

        public string? FeedbackTh { get; init; }

        public string Next { get; init; } = string.Empty;
    }
}
