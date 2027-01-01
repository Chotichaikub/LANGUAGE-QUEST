using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Application.Content;

/// <summary>
/// One quest content file, <c>content/&lt;lang&gt;/quests/&lt;CEFR&gt;/&lt;QUEST-CODE&gt;.json</c> (MVP2 §5, schemaVersion 1).
/// The files are the source of truth for quests and steps; the importer writes them to the database.
/// </summary>
public sealed class QuestContentFile
{
    public const int CurrentSchemaVersion = 1;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public int SchemaVersion { get; init; }

    /// <summary>Stable numeric id (kept from MVP1 for the first 10 quests; new quests use the next free number).</summary>
    public int QuestId { get; init; }

    public string QuestCode { get; init; } = string.Empty;

    /// <summary>MVP1 code of the same quest (e.g. "CITY-001"); the importer renames the row and the API still accepts it.</summary>
    public string? LegacyCode { get; init; }

    public int ContentVersion { get; init; }

    /// <summary>ready (has steps) | planned (listed on the board, cannot be started).</summary>
    public string Status { get; init; } = "ready";

    public string LanguageCode { get; init; } = string.Empty;

    public string CefrReference { get; init; } = string.Empty;

    public string ZoneCode { get; init; } = string.Empty;

    public string LocationCode { get; init; } = string.Empty;

    public string QuestType { get; init; } = "Story";

    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public ScenarioContent? Scenario { get; init; }

    public IReadOnlyList<string> Objectives { get; init; } = [];

    public IReadOnlyList<string> Skills { get; init; } = [];

    public IReadOnlyList<string> Prerequisites { get; init; } = [];

    public int EstimatedMinutes { get; init; }

    public int? PassScore { get; init; }

    public bool IsCheckpoint { get; init; }

    public RewardContent Rewards { get; init; } = new();

    public int SortOrder { get; init; }

    public IReadOnlyList<JsonElement> Steps { get; init; } = [];

    public sealed class ScenarioContent
    {
        public string? Location { get; init; }

        public string? NpcRole { get; init; }

        public string? NpcCode { get; init; }

        public string? Context { get; init; }
    }

    public sealed class RewardContent
    {
        public int Exp { get; init; }

        public int Coins { get; init; }
    }

    /// <summary>Default pass score: 75 for checkpoints, 70 otherwise (MVP2 §6).</summary>
    public int EffectivePassScore => PassScore ?? (IsCheckpoint ? 75 : 70);

    public bool IsPlanned => string.Equals(Status, "planned", StringComparison.Ordinal);

    public static (QuestContentFile? File, string? Error) Parse(string json)
    {
        try
        {
            var file = JsonSerializer.Deserialize<QuestContentFile>(json, JsonOptions);
            return file is null ? (null, "empty file") : (file, null);
        }
        catch (JsonException ex)
        {
            return (null, "invalid JSON: " + ex.Message);
        }
    }
}

/// <summary>A step of a content file: order, id, type, instruction + the type's fields (stored as ContentJson).</summary>
public sealed record ContentStep(int Order, string Id, string Type, string StoredType, string Instruction, string ContentJson, QuestStepContent? Content);

/// <summary>Step type names: MVP2 names map to the engine's types (old names stay valid).</summary>
public static class ContentStepTypes
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["DialogueChoice"] = "Dialogue",
        ["GuidedDialogue"] = "Dialogue",
        ["Dialogue"] = "Dialogue",
        ["LearnVocabulary"] = "Vocabulary",
        ["Vocabulary"] = "Vocabulary",
        ["ReadAndAnswer"] = "MultipleChoice",
        ["MultipleChoice"] = "MultipleChoice",
        ["ListenAndSelect"] = "Listening",
        ["Listening"] = "Listening",
        ["SpeakResponse"] = "Speaking",
        ["Speaking"] = "Speaking",
        ["WriteResponse"] = "Writing",
        ["Writing"] = "Writing",
        ["MatchVocabulary"] = "MatchVocabulary",
        ["ArrangeSentence"] = "ArrangeSentence",
        ["RolePlay"] = "RolePlay",
    };

    /// <summary>MVP2 types that are planned for later phases (Reflection/Review).</summary>
    public static readonly IReadOnlySet<string> Planned = new HashSet<string>(StringComparer.Ordinal) { "Reflection", "Review" };

    public static string? StoredType(string type) => Aliases.GetValueOrDefault(type ?? string.Empty);

    /// <summary>Splits a step object into its header and the type's content JSON.</summary>
    public static ContentStep? Read(JsonElement step)
    {
        if (step.ValueKind != JsonValueKind.Object) return null;
        int order = step.TryGetProperty("order", out var o) && o.ValueKind == JsonValueKind.Number ? o.GetInt32() : 0;
        string id = step.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString() ?? string.Empty : string.Empty;
        string type = step.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? string.Empty : string.Empty;
        string instruction = step.TryGetProperty("instruction", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? string.Empty : string.Empty;

        var rest = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var p in step.EnumerateObject())
        {
            if (p.Name is "order" or "id" or "type" or "instruction") continue;
            rest[p.Name] = p.Value;
        }

        var contentJson = JsonSerializer.Serialize(rest);
        var stored = StoredType(type) ?? string.Empty;
        return new ContentStep(order, id, type, stored, instruction, contentJson, QuestStepContent.Parse(contentJson));
    }
}

/// <summary>What the validator may reference (from the database or, in tests, from the seed data).</summary>
public sealed record ContentCatalog(
    IReadOnlySet<string> Languages,
    IReadOnlyDictionary<string, string> LocationZones,
    IReadOnlySet<string> Npcs,
    IReadOnlySet<string> Dialogues);

public sealed record ContentIssue(string Source, string Message)
{
    public override string ToString() => Source + ": " + Message;
}

/// <summary>
/// Content validation (MVP2 §11): unique ids and codes, valid CEFR / zone / location / type, required fields per
/// step type, sample answers that pass their own rubric, prerequisites that exist and form no cycle.
/// Pure: runs in unit tests, CI and the importer.
/// </summary>
public static partial class QuestContentValidator
{
    public static readonly IReadOnlySet<string> CefrLevels = new HashSet<string>(StringComparer.Ordinal) { "A1", "A2", "B1", "B2", "C1" };

    /// <summary>MVP2 zone codes and the code segment used in quest codes.</summary>
    public static readonly IReadOnlyDictionary<string, string> ZoneCodeSegment = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["HOME"] = "HOME", ["SCHOOL"] = "SCHOOL", ["CITY"] = "CITY", ["TRAVEL"] = "TRAVEL",
        ["OFFICE"] = "OFFICE", ["BUSINESS"] = "BIZ", ["CAREER"] = "CAREER", ["COMMUNITY"] = "COMM",
    };

    public static readonly IReadOnlySet<string> QuestTypes = Enum.GetNames<Domain.Common.QuestType>().ToHashSet(StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> SkillTags = new HashSet<string>(StringComparer.Ordinal)
    {
        "Listening", "Speaking", "Reading", "Writing", "Vocabulary", "Grammar", "Pragmatics",
    };

    [GeneratedRegex("^(A1|A2|B1|B2|C1)-(HOME|SCHOOL|CITY|TRAVEL|OFFICE|BIZ|CAREER|COMM)-[0-9]{3}$")]
    private static partial Regex QuestCodePattern();

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex StepIdPattern();

    public static IReadOnlyList<ContentIssue> Validate(IReadOnlyList<(string Source, QuestContentFile File)> files, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(catalog);
        var issues = new List<ContentIssue>();

        foreach (var group in files.GroupBy(f => f.File.QuestId).Where(g => g.Count() > 1))
            issues.Add(new(string.Join(", ", group.Select(g => g.Source)), $"questId {group.Key} is used more than once."));
        foreach (var group in files.GroupBy(f => f.File.QuestCode, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(string.Join(", ", group.Select(g => g.Source)), $"questCode {group.Key} is used more than once."));
        var allCodes = files.Select(f => f.File.QuestCode).ToHashSet(StringComparer.Ordinal);
        foreach (var (source, file) in files.Where(f => f.File.LegacyCode is not null))
        {
            if (allCodes.Contains(file.LegacyCode!)) issues.Add(new(source, $"legacyCode {file.LegacyCode} is another quest's code."));
        }

        foreach (var group in files.Where(f => f.File.LegacyCode is not null).GroupBy(f => f.File.LegacyCode, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(string.Join(", ", group.Select(g => g.Source)), $"legacyCode {group.Key} is used more than once."));

        foreach (var (source, file) in files) ValidateFile(source, file, catalog, issues);

        ValidatePrerequisites(files, issues);
        return issues;
    }

    private static void ValidateFile(string source, QuestContentFile f, ContentCatalog catalog, List<ContentIssue> issues)
    {
        void Add(string message) => issues.Add(new(source, message));

        if (f.SchemaVersion != QuestContentFile.CurrentSchemaVersion) Add($"schemaVersion must be {QuestContentFile.CurrentSchemaVersion}.");
        if (f.QuestId <= 0) Add("questId must be a positive number.");
        if (!QuestCodePattern().IsMatch(f.QuestCode)) Add($"questCode '{f.QuestCode}' must look like A1-CITY-001.");
        else if (!f.QuestCode.StartsWith(f.CefrReference + "-", StringComparison.Ordinal)) Add("questCode must start with its cefrReference.");
        if (f.ContentVersion < 1) Add("contentVersion must be 1 or more.");
        if (f.Status is not ("ready" or "planned")) Add("status must be 'ready' or 'planned'.");
        if (!catalog.Languages.Contains(f.LanguageCode)) Add($"languageCode '{f.LanguageCode}' is unknown or inactive.");
        if (!CefrLevels.Contains(f.CefrReference)) Add($"cefrReference '{f.CefrReference}' must be A1, A2, B1, B2 or C1.");
        if (!ZoneCodeSegment.TryGetValue(f.ZoneCode, out var segment)) Add($"zoneCode '{f.ZoneCode}' is not an MVP2 zone.");
        else if (QuestCodePattern().IsMatch(f.QuestCode) && f.QuestCode.Split('-')[1] != segment) Add($"questCode must use the zone segment {segment}.");
        if (!catalog.LocationZones.TryGetValue(f.LocationCode, out var locationZone)) Add($"locationCode '{f.LocationCode}' does not exist.");
        else if (locationZone != f.ZoneCode) Add($"location {f.LocationCode} is in zone {locationZone}, not {f.ZoneCode}.");
        if (!QuestTypes.Contains(f.QuestType)) Add($"questType '{f.QuestType}' is unknown.");
        if (string.IsNullOrWhiteSpace(f.Title) || f.Title.Length > 100) Add("title is required (max 100 characters).");
        if (f.Description is { Length: > 1000 }) Add("description is too long (max 1000).");
        if (f.EstimatedMinutes is < 1 or > 60) Add("estimatedMinutes must be 1-60.");
        if (f.EffectivePassScore is < 0 or > 100) Add("passScore must be 0-100.");
        if (f.Rewards.Exp is < 0 or > 1000 || f.Rewards.Coins is < 0 or > 1000) Add("rewards must be 0-1000.");
        if (f.Skills.Any(s => !SkillTags.Contains(s))) Add("skills may only be: " + string.Join(", ", SkillTags) + ".");
        if (f.Scenario?.NpcCode is { } npc && !catalog.Npcs.Contains(npc)) Add($"scenario.npcCode '{npc}' does not exist.");

        if (f.IsPlanned)
        {
            if (f.Steps.Count > 0) Add("planned quests have no steps (set status 'ready').");
            return;
        }

        if (f.Objectives.Count == 0) Add("ready quests need at least one objective.");
        if (f.Skills.Count == 0) Add("ready quests need at least one skill tag.");
        if (f.Steps.Count == 0) Add("ready quests need at least one step.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < f.Steps.Count; index++)
        {
            var step = ContentStepTypes.Read(f.Steps[index]);
            string where = $"step {index + 1}";
            if (step is null)
            {
                Add(where + " must be an object.");
                continue;
            }

            void StepIssue(string message) => Add(where + " (" + (step.Id.Length > 0 ? step.Id : "?") + "): " + message);

            if (step.Order != index + 1) StepIssue($"order must be {index + 1} (steps are numbered 1, 2, 3 …).");
            if (!StepIdPattern().IsMatch(step.Id) || step.Id.Length > 40) StepIssue("id must be lower-case words with '-' (max 40).");
            else if (!ids.Add(step.Id)) StepIssue("id is used twice in this quest.");
            if (string.IsNullOrWhiteSpace(step.Instruction) || step.Instruction.Length > 500) StepIssue("instruction is required (max 500).");
            if (step.StoredType.Length == 0)
            {
                StepIssue(ContentStepTypes.Planned.Contains(step.Type)
                    ? $"type '{step.Type}' comes in a later MVP2 phase."
                    : $"type '{step.Type}' is unknown.");
                continue;
            }

            if (step.Content is null)
            {
                StepIssue("fields do not match the step contract.");
                continue;
            }

            ValidateStep(step, step.Content, catalog, StepIssue);
        }
    }

    private static void ValidateStep(ContentStep step, QuestStepContent c, ContentCatalog catalog, Action<string> issue)
    {
        switch (step.StoredType)
        {
            case "Dialogue":
                if (c.DialogueCode is null || !catalog.Dialogues.Contains(c.DialogueCode)) issue($"dialogueCode '{c.DialogueCode}' does not exist.");
                if (c.NpcCode is null || !catalog.Npcs.Contains(c.NpcCode)) issue($"npcCode '{c.NpcCode}' does not exist.");
                break;

            case "Vocabulary":
                if (c.Words is not { Count: > 0 } || c.Words.Any(w => string.IsNullOrWhiteSpace(w.Word) || string.IsNullOrWhiteSpace(w.MeaningTh)))
                    issue("words need word and meaningTh.");
                break;

            case "MultipleChoice":
            case "Listening":
                if (string.IsNullOrWhiteSpace(c.Question)) issue("question is required.");
                if (c.Options is not { Count: >= 2 } || c.Options.Select(o => o.Id).Distinct().Count() != c.Options.Count) issue("at least 2 options with distinct ids.");
                else if (c.Options.All(o => o.Id != c.CorrectOptionId)) issue("correctOptionId must be one of the options.");
                if (string.IsNullOrWhiteSpace(c.HintTh)) issue("hintTh is required.");
                if (step.StoredType == "Listening" && string.IsNullOrWhiteSpace(c.Transcript)) issue("transcript is required (text fallback until audio exists).");
                break;

            case "Speaking":
            case "Writing":
                if (string.IsNullOrWhiteSpace(c.Prompt)) issue("prompt is required.");
                if (string.IsNullOrWhiteSpace(c.SampleAnswer)) issue("sampleAnswer is required.");
                if (string.IsNullOrWhiteSpace(c.HintTh)) issue("hintTh is required.");
                if (step.StoredType == "Speaking" && !c.AllowTextFallback) issue("allowTextFallback must be true (text mode is always available).");
                if (FreeTextEvaluator.Concepts(c).Count == 0 && (c.AcceptedAnswers ?? []).Count == 0) issue("requiredConcepts or acceptedAnswers are required.");
                if ((c.RequiredConcepts ?? []).Any(k => string.IsNullOrWhiteSpace(k.LabelTh) || k.Any is not { Count: > 0 }))
                    issue("each required concept needs labelTh and at least one alternative in 'any'.");
                if ((c.RequiredConcepts ?? []).Any(k => k.Dimension is not (null or "taskCompletion" or "vocabulary" or "grammar" or "pragmatics")))
                    issue("concept dimension must be taskCompletion, vocabulary, grammar or pragmatics.");
                bool hasConcepts = FreeTextEvaluator.Concepts(c).Count > 0;
                bool Covers(string text) => hasConcepts ? FreeTextEvaluator.Score(c, text).Missing.Count == 0 : FreeTextEvaluator.Score(c, text).Passed;
                if (!string.IsNullOrWhiteSpace(c.SampleAnswer) && !Covers(c.SampleAnswer))
                    issue("sampleAnswer does not pass its own rubric.");
                // An accepted answer always matches itself, so check it against the concepts alone
                // (otherwise a wrong accepted answer would silently widen what passes).
                foreach (var accepted in c.AcceptedAnswers ?? [])
                {
                    if (hasConcepts && !Covers(accepted)) issue($"accepted answer \"{accepted}\" does not pass the rubric.");
                }

                break;

            case "MatchVocabulary":
                var pairs = c.Pairs ?? [];
                if (pairs.Count is < 2 or > 8) issue("2-8 pairs are required.");
                if (pairs.Select(p => p.Id).Distinct().Count() != pairs.Count || pairs.Any(p => string.IsNullOrWhiteSpace(p.Id))) issue("pair ids must be distinct.");
                if (pairs.Select(p => p.Left).Distinct().Count() != pairs.Count || pairs.Select(p => p.Right).Distinct().Count() != pairs.Count)
                    issue("left and right texts must be distinct.");
                break;

            case "RolePlay":
                ValidateRolePlay(c, catalog, issue);
                break;

            case "ArrangeSentence":
                var words = StepShuffle.Words(c.Sentence);
                if (words.Count is < 3 or > 12) issue("sentence must have 3-12 words.");
                if (string.IsNullOrWhiteSpace(c.HintTh)) issue("hintTh is required.");
                break;
        }
    }

    private static void ValidateRolePlay(QuestStepContent c, ContentCatalog catalog, Action<string> issue)
    {
        if (c.NpcCode is null || !catalog.Npcs.Contains(c.NpcCode)) issue($"npcCode '{c.NpcCode}' does not exist.");
        if (string.IsNullOrWhiteSpace(c.Scenario) || c.Scenario.Length > 500) issue("scenario is required (max 500).");
        if (string.IsNullOrWhiteSpace(c.GoalTh)) issue("goalTh is required.");
        if (string.IsNullOrWhiteSpace(c.ClosingLine)) issue("closingLine is required.");
        var turns = c.Turns ?? [];
        if (turns.Count < Ai.RolePlayRules.MinTurns || turns.Count > Ai.RolePlayRules.MaxTurns)
            issue($"{Ai.RolePlayRules.MinTurns}-{Ai.RolePlayRules.MaxTurns} turns are required.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var turn in turns)
        {
            var where = "turn " + (string.IsNullOrWhiteSpace(turn.Id) ? "?" : turn.Id) + ": ";
            if (string.IsNullOrWhiteSpace(turn.Id) || !ids.Add(turn.Id)) issue(where + "id is required and must be unique.");
            if (string.IsNullOrWhiteSpace(turn.NpcLine)) issue(where + "npcLine is required.");
            if (string.IsNullOrWhiteSpace(turn.NpcLineTh)) issue(where + "npcLineTh is required.");
            if (string.IsNullOrWhiteSpace(turn.HintTh)) issue(where + "hintTh is required.");
            if (string.IsNullOrWhiteSpace(turn.SampleAnswer)) issue(where + "sampleAnswer is required.");
            if (turn.RequiredConcepts is not { Count: > 0 } || turn.RequiredConcepts.Any(k => string.IsNullOrWhiteSpace(k.LabelTh) || k.Any is not { Count: > 0 }))
            {
                issue(where + "requiredConcepts need labelTh and alternatives.");
                continue;
            }

            if ((turn.RequiredConcepts ?? []).Any(k => k.Dimension is not (null or "taskCompletion" or "vocabulary" or "grammar" or "pragmatics")))
                issue(where + "concept dimension must be taskCompletion, vocabulary, grammar or pragmatics.");
            var rubric = turn.AsRubric();
            bool Covers(string text) => FreeTextEvaluator.Score(rubric, text).Missing.Count == 0;
            if (!string.IsNullOrWhiteSpace(turn.SampleAnswer) && !Covers(turn.SampleAnswer)) issue(where + "sampleAnswer does not pass its own rubric.");
            foreach (var accepted in turn.AcceptedAnswers ?? [])
            {
                if (!Covers(accepted)) issue(where + $"accepted answer \"{accepted}\" does not pass the rubric.");
            }

            var choices = turn.Choices ?? [];
            if (choices.Count is < 2 or > 4 || choices.Distinct(StringComparer.Ordinal).Count() != choices.Count) issue(where + "2-4 distinct choices are required.");
            else
            {
                if (!choices.Any(ch => FreeTextEvaluator.Score(rubric, ch).Passed)) issue(where + "at least one choice must pass the rubric.");
                if (choices.All(ch => FreeTextEvaluator.Score(rubric, ch).Passed)) issue(where + "at least one choice must not pass (choices are a test, not a free answer).");
            }

            foreach (var text in new[] { turn.NpcLine, turn.SampleAnswer }.Concat(choices).Concat(turn.AcceptedAnswers ?? []))
            {
                if (Ai.SafetyGuard.Check(text).Count > 0) issue(where + $"text \"{text}\" is flagged by the safety guard.");
            }
        }
    }

    private static void ValidatePrerequisites(IReadOnlyList<(string Source, QuestContentFile File)> files, List<ContentIssue> issues)
    {
        var byCode = files.GroupBy(f => f.File.QuestCode, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var (source, file) in files)
        {
            foreach (var required in file.Prerequisites)
            {
                if (required == file.QuestCode) issues.Add(new(source, "a quest cannot require itself."));
                else if (!byCode.TryGetValue(required, out var other)) issues.Add(new(source, $"prerequisite {required} does not exist."));
                else if (string.CompareOrdinal(other.File.CefrReference, file.CefrReference) > 0)
                    issues.Add(new(source, $"prerequisite {required} is a higher level ({other.File.CefrReference}) than this quest."));
            }
        }

        // Cycle detection (depth-first search with colours).
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();
        bool Visit(string code)
        {
            if (state.TryGetValue(code, out var s))
            {
                if (s == 1)
                {
                    var cycle = stack.SkipWhile(c => c != code).Append(code);
                    issues.Add(new(byCode[code].Source, "prerequisite cycle: " + string.Join(" → ", cycle)));
                    return true;
                }

                return false;
            }

            state[code] = 1;
            stack.Add(code);
            foreach (var next in byCode[code].File.Prerequisites.Where(byCode.ContainsKey))
            {
                if (Visit(next)) return true;
            }

            stack.RemoveAt(stack.Count - 1);
            state[code] = 2;
            return false;
        }

        foreach (var code in byCode.Keys.Order(StringComparer.Ordinal))
        {
            if (!state.ContainsKey(code) && Visit(code)) break;
        }
    }
}
