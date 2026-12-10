using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LanguageQuest.Application.Quests;

/// <summary>Server-side view of a step's ContentJson: what the client may see, and how answers are checked.</summary>
public sealed class QuestStepContent
{
    public const int MaxAnswerLength = 300;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    // Dialogue
    public string? NpcCode { get; init; }

    public string? DialogueCode { get; init; }

    // Vocabulary
    public IReadOnlyList<VocabularyEntry>? Words { get; init; }

    // MultipleChoice
    public string? Question { get; init; }

    public IReadOnlyList<Option>? Options { get; init; }

    public string? CorrectOptionId { get; init; }

    public string? HintTh { get; init; }

    // Speaking / Writing
    public string? Prompt { get; init; }

    public IReadOnlyList<string>? ExpectedPhrases { get; init; }

    public string? SampleAnswer { get; init; }

    public bool AllowTextFallback { get; init; }

    /// <summary>Optional: mistake type recorded when this step is failed (Grammar, Vocabulary, Comprehension, Politeness).</summary>
    public string? MistakeType { get; init; }

    /// <summary>Parses ContentJson. Returns null for invalid JSON (logged by the caller as a data bug).</summary>
    public static QuestStepContent? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<QuestStepContent>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Client view of the step: answers stripped.</summary>
    public QuestStepDto ToClient(int stepOrder, string stepType, string instruction) => new(
        stepOrder,
        stepType,
        instruction,
        NpcCode,
        DialogueCode,
        [.. (Words ?? []).Select(w => new VocabularyWordDto(w.Word, w.MeaningTh, w.Example))],
        Question,
        [.. (Options ?? []).Select(o => new ChoiceOptionDto(o.Id, o.Text))],
        HintTh,
        Prompt,
        AllowTextFallback);

    /// <summary>
    /// Checks an answer. Returns null with a validation message when the request does not fit the step type.
    /// </summary>
    public (StepEvaluation? Result, string? ValidationError) Evaluate(string stepType, SubmitStepRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        switch (stepType)
        {
            case "Dialogue":
            case "Vocabulary":
                return request.Completed is true
                    ? (new StepEvaluation(true, "เยี่ยม! ไปขั้นต่อไปกัน", null), null)
                    : (null, "completed must be true for this step.");

            case "MultipleChoice":
            {
                var chosen = request.OptionId?.Trim();
                if (string.IsNullOrEmpty(chosen) || (Options ?? []).All(o => o.Id != chosen))
                {
                    return (null, "optionId must be one of the step's options.");
                }

                return string.Equals(chosen, CorrectOptionId, StringComparison.Ordinal)
                    ? (new StepEvaluation(true, "ถูกต้อง!", null), null)
                    : (new StepEvaluation(false, string.IsNullOrWhiteSpace(HintTh) ? "ยังไม่ถูก ลองอีกครั้ง" : "ยังไม่ถูก: " + HintTh, null), null);
            }

            case "Speaking":
            case "Writing":
            {
                if (stepType == "Speaking" && !AllowTextFallback)
                {
                    return (null, "This speaking step needs voice input (available in a later phase).");
                }

                var text = request.Text?.Trim();
                if (string.IsNullOrEmpty(text) || text.Length > MaxAnswerLength)
                {
                    return (null, $"text is required (1-{MaxAnswerLength} characters).");
                }

                var normalized = Normalize(text);
                var missing = (ExpectedPhrases ?? [])
                    .Where(p => !ContainsPhrase(normalized, Normalize(p)))
                    .ToList();
                return missing.Count == 0
                    ? (new StepEvaluation(true, "ยอดเยี่ยม! ประโยคครบถ้วน", SampleAnswer), null)
                    : (new StepEvaluation(false, "ยังขาดคำว่า: " + string.Join(", ", missing), null), null);
            }

            default:
                return (null, $"Step type '{stepType}' is not supported yet.");
        }
    }

    /// <summary>Lower case, letters/digits/apostrophes kept, everything else becomes single spaces.</summary>
    public static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        bool space = true;
        foreach (var c in text.Normalize(NormalizationForm.FormKC).ToLower(CultureInfo.InvariantCulture))
        {
            if (char.IsLetterOrDigit(c) || c is '\'' or '’')
            {
                sb.Append(c == '’' ? '\'' : c);
                space = false;
            }
            else if (!space)
            {
                sb.Append(' ');
                space = true;
            }
        }

        return sb.ToString().Trim();
    }

    /// <summary>Whole-word phrase match on normalized text ("to go" matches "to go please", not "togo").</summary>
    private static bool ContainsPhrase(string normalizedText, string normalizedPhrase) =>
        normalizedPhrase.Length > 0 && $" {normalizedText} ".Contains($" {normalizedPhrase} ", StringComparison.Ordinal);

    public sealed record VocabularyEntry(string Word, string MeaningTh, string? Example);

    public sealed record Option(string Id, string Text);
}

/// <param name="SampleAnswer">Model answer revealed after passing (Speaking/Writing).</param>
public sealed record StepEvaluation(bool Passed, string FeedbackTh, string? SampleAnswer);

/// <summary>Learning score: 100 minus 10 per wrong answer, never below 0 (handoff §4: reward understanding, not speed).</summary>
public static class QuestScoring
{
    public const int PenaltyPerMistake = 10;

    public static int Score(int mistakeCount) => Math.Clamp(100 - (PenaltyPerMistake * Math.Max(0, mistakeCount)), 0, 100);
}
