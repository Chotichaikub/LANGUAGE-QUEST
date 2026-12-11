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

    // ---- MVP2 (M2.1) ----

    /// <summary>Listening: what is heard. Shown as text until audio exists (no pronunciation is inferred from it).</summary>
    public string? Transcript { get; init; }

    /// <summary>Listening: audio asset key for later (e.g. "audio/a1/order-coffee-01").</summary>
    public string? StimulusKey { get; init; }

    /// <summary>MatchVocabulary: pairs to match.</summary>
    public IReadOnlyList<Pair>? Pairs { get; init; }

    /// <summary>ArrangeSentence: the sentence; its words are shuffled into tiles.</summary>
    public string? Sentence { get; init; }

    /// <summary>ArrangeSentence: other correct word orders.</summary>
    public IReadOnlyList<string>? AcceptedOrders { get; init; }

    /// <summary>Speaking / Writing: complete answers that are correct (paraphrases are matched by similarity).</summary>
    public IReadOnlyList<string>? AcceptedAnswers { get; init; }

    /// <summary>Speaking / Writing: ideas the answer must contain; any of the alternatives counts.</summary>
    public IReadOnlyList<Concept>? RequiredConcepts { get; init; }

    // ---- MVP2 M2.5: RolePlay ----

    /// <summary>RolePlay: the situation, shown to the player before the conversation.</summary>
    public string? Scenario { get; init; }

    /// <summary>RolePlay: what the player must achieve, in Thai.</summary>
    public string? GoalTh { get; init; }

    /// <summary>RolePlay: the NPC's lines; each needs a reply that passes its rubric.</summary>
    public IReadOnlyList<RolePlayTurn>? Turns { get; init; }

    /// <summary>RolePlay: what the NPC says after the last turn.</summary>
    public string? ClosingLine { get; init; }

    public string? ClosingLineTh { get; init; }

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

    /// <summary>Client view of the step: answers stripped; match options and tiles shuffled with <paramref name="shuffleSeed"/>.</summary>
    public QuestStepDto ToClient(int stepOrder, string stepType, string instruction, string? stepKey = null, string? shuffleSeed = null)
    {
        var seed = shuffleSeed ?? stepOrder.ToString(CultureInfo.InvariantCulture);
        return new QuestStepDto(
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
            AllowTextFallback)
        {
            StepKey = stepKey ?? string.Empty,
            Transcript = Transcript,
            StimulusKey = StimulusKey,
            MatchLeft = [.. (Pairs ?? []).Select(p => new ChoiceOptionDto(p.Id, p.Left))],
            MatchRight = stepType == "MatchVocabulary" ? [.. StepShuffle.MatchRight(this, seed).Select(r => new ChoiceOptionDto(r.Id, r.Text))] : [],
            Tiles = stepType == "ArrangeSentence" ? [.. StepShuffle.Tiles(this, seed).Select(t => new ChoiceOptionDto(t.Id, t.Text))] : [],
            Prompt = stepType == "RolePlay" ? Scenario : Prompt,
            HintTh = stepType == "RolePlay" ? GoalTh : HintTh,
            TurnCount = stepType == "RolePlay" ? (Turns ?? []).Count : 0,
        };
    }

    /// <summary>
    /// Checks an answer with the evaluator of <paramref name="stepType"/> (<see cref="StepEvaluators"/>).
    /// Returns null with a validation message when the request does not fit the step type.
    /// </summary>
    public (StepEvaluation? Result, string? ValidationError) Evaluate(string stepType, SubmitStepRequest request, string? shuffleSeed = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var evaluator = StepEvaluators.For(stepType);
        return evaluator is null
            ? (null, $"Step type '{stepType}' is not supported yet.")
            : evaluator.Evaluate(this, request, shuffleSeed ?? string.Empty);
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
    public static bool ContainsPhrase(string normalizedText, string normalizedPhrase) =>
        normalizedPhrase.Length > 0 && $" {normalizedText} ".Contains($" {normalizedPhrase} ", StringComparison.Ordinal);

    public sealed record VocabularyEntry(string Word, string MeaningTh, string? Example);

    public sealed record Option(string Id, string Text);

    public sealed record Pair(string Id, string Left, string Right);

    /// <summary>One NPC line of a RolePlay and the rubric of the player's reply (never sent to the client).</summary>
    /// <param name="Choices">Replies the player can pick (guided help); at least one passes and one does not.</param>
    public sealed record RolePlayTurn(
        string Id,
        string NpcLine,
        string? NpcLineTh,
        string? HintTh,
        IReadOnlyList<string>? Choices,
        IReadOnlyList<Concept>? RequiredConcepts,
        IReadOnlyList<string>? AcceptedAnswers,
        string? SampleAnswer)
    {
        /// <summary>The turn as a free-text rubric (scored like a Speaking step).</summary>
        public QuestStepContent AsRubric() => new()
        {
            RequiredConcepts = RequiredConcepts,
            AcceptedAnswers = AcceptedAnswers,
            SampleAnswer = SampleAnswer,
            HintTh = HintTh,
            AllowTextFallback = true,
        };
    }

    /// <param name="Dimension">taskCompletion (default) | vocabulary | grammar | pragmatics.</param>
    public sealed record Concept(string LabelTh, IReadOnlyList<string> Any, string? Dimension = null);
}

/// <param name="SampleAnswer">Model answer revealed after passing (Speaking/Writing).</param>
/// <param name="Score">0–100 for this attempt (MVP2).</param>
/// <param name="Dimensions">Dimension scores 0–100, e.g. taskCompletion, meaning, pragmatics (MVP2 §6).</param>
public sealed record StepEvaluation(bool Passed, string FeedbackTh, string? SampleAnswer, int Score = -1, IReadOnlyDictionary<string, int>? Dimensions = null)
{
    public int FinalScore => Score >= 0 ? Score : (Passed ? 100 : 0);

    public IReadOnlyDictionary<string, int> FinalDimensions => Dimensions ?? new Dictionary<string, int>();
}

/// <summary>Learning score: 100 minus 10 per wrong answer, never below 0 (handoff §4: reward understanding, not speed).</summary>
public static class QuestScoring
{
    public const int PenaltyPerMistake = 10;

    /// <summary>MVP2 §6: a normal quest passes at 70; checkpoints at 75 (set in content).</summary>
    public const int DefaultPassScore = 70;

    public static int Score(int mistakeCount) => Math.Clamp(100 - (PenaltyPerMistake * Math.Max(0, mistakeCount)), 0, 100);
}
