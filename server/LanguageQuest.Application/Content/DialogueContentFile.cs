using System.Text.Json;
using System.Text.Json.Serialization;
using LanguageQuest.Application.Dialogues;

namespace LanguageQuest.Application.Content;

/// <summary>
/// MVP2 M2.2: NPCs as content (<c>content/en/npcs.json</c>). Upserted by code; seeded NPCs (Sam, Mia) may be listed too.
/// </summary>
public sealed class NpcContentFile
{
    public int SchemaVersion { get; init; }

    public IReadOnlyList<NpcEntry> Npcs { get; init; } = [];

    public sealed class NpcEntry
    {
        public string NpcCode { get; init; } = string.Empty;

        public string DisplayName { get; init; } = string.Empty;

        /// <summary>A <c>NpcRole</c> name, e.g. Waiter, Receptionist.</summary>
        public string Role { get; init; } = string.Empty;

        public string LocationCode { get; init; } = string.Empty;

        public int SortOrder { get; init; }
    }

    public static (NpcContentFile? File, string? Error) Parse(string json) => ContentJson.Parse<NpcContentFile>(json);
}

/// <summary>
/// MVP2 M2.2: a guided dialogue as content (<c>content/en/dialogues/&lt;DIALOGUE-CODE&gt;.json</c>). The graph
/// (startNodeId + nodes) follows <see cref="DialogueContent"/>, the same contract the Unity dialogue runner plays.
/// </summary>
public sealed class DialogueContentFile
{
    public int SchemaVersion { get; init; }

    public string DialogueCode { get; init; } = string.Empty;

    public string NpcCode { get; init; } = string.Empty;

    /// <summary>The quest this dialogue belongs to (its GuidedDialogue step), or null for small talk.</summary>
    public string? QuestCode { get; init; }

    public string LevelCode { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public int SortOrder { get; init; }

    public string StartNodeId { get; init; } = string.Empty;

    public IReadOnlyList<JsonElement> Nodes { get; init; } = [];

    /// <summary>The graph as stored in <c>Dialogues.ContentJson</c> (startNodeId + nodes).</summary>
    public string GraphJson() => JsonSerializer.Serialize(new { startNodeId = StartNodeId, nodes = Nodes });

    public static (DialogueContentFile? File, string? Error) Parse(string json) => ContentJson.Parse<DialogueContentFile>(json);
}

internal static class ContentJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
    };

    public static (T? File, string? Error) Parse<T>(string json)
        where T : class
    {
        try
        {
            var file = JsonSerializer.Deserialize<T>(json, Options);
            return file is null ? (null, "empty file") : (file, null);
        }
        catch (JsonException ex)
        {
            return (null, "invalid JSON: " + ex.Message);
        }
    }
}

/// <summary>
/// Validates NPC and dialogue content and returns the catalog quests may reference (database + content).
/// Pure, like <see cref="QuestContentValidator"/>.
/// </summary>
public static class WorldContentValidator
{
    public static readonly IReadOnlySet<string> Roles = Enum.GetNames<Domain.Common.NpcRole>().ToHashSet(StringComparer.Ordinal);

    public static (IReadOnlyList<ContentIssue> Issues, ContentCatalog Catalog) Validate(
        (string Source, NpcContentFile File)? npcs,
        IReadOnlyList<(string Source, DialogueContentFile File)> dialogues,
        IReadOnlyList<(string Source, QuestContentFile File)> quests,
        ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(dialogues);
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(catalog);
        var issues = new List<ContentIssue>();
        var npcCodes = new HashSet<string>(catalog.Npcs, StringComparer.Ordinal);

        if (npcs is { } n)
        {
            if (n.File.SchemaVersion != 1) issues.Add(new(n.Source, "schemaVersion must be 1."));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in n.File.Npcs)
            {
                string where = "npc " + (npc.NpcCode.Length > 0 ? npc.NpcCode : "?");
                void Add(string message) => issues.Add(new(n.Source, where + ": " + message));
                if (!NpcCodePattern(npc.NpcCode)) Add("npcCode must be UPPER_CASE (max 30).");
                else if (!seen.Add(npc.NpcCode)) Add("npcCode is used twice.");
                if (string.IsNullOrWhiteSpace(npc.DisplayName) || npc.DisplayName.Length > 50) Add("displayName is required (max 50).");
                if (!Roles.Contains(npc.Role)) Add($"role '{npc.Role}' is unknown (use one of: {string.Join(", ", Roles)}).");
                if (!catalog.LocationZones.ContainsKey(npc.LocationCode)) Add($"locationCode '{npc.LocationCode}' does not exist.");
                npcCodes.Add(npc.NpcCode);
            }
        }

        var questCodes = quests.Select(q => q.File.QuestCode).ToHashSet(StringComparer.Ordinal);
        var dialogueCodes = new HashSet<string>(catalog.Dialogues, StringComparer.Ordinal);
        var contentDialogues = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (source, d) in dialogues)
        {
            void Add(string message) => issues.Add(new(source, message));
            if (d.SchemaVersion != 1) Add("schemaVersion must be 1.");
            if (!DialogueCodePattern(d.DialogueCode)) Add("dialogueCode must look like DLG-A1-HOME-002-FAMILY (max 40).");
            else if (!contentDialogues.Add(d.DialogueCode)) Add($"dialogueCode {d.DialogueCode} is used twice.");
            if (!npcCodes.Contains(d.NpcCode)) Add($"npcCode '{d.NpcCode}' does not exist (add it to npcs.json).");
            if (d.QuestCode is { } q && !questCodes.Contains(q)) Add($"questCode '{q}' does not exist.");
            if (!QuestContentValidator.CefrLevels.Contains(d.LevelCode)) Add($"levelCode '{d.LevelCode}' must be A1, A2, B1, B2 or C1.");
            if (string.IsNullOrWhiteSpace(d.Title) || d.Title.Length > 100) Add("title is required (max 100).");
            var (_, errors) = DialogueContent.Parse(d.GraphJson());
            foreach (var error in errors) Add("graph: " + error);
            dialogueCodes.Add(d.DialogueCode);
        }

        // Quests: the dialogue step must use a dialogue of this quest, and its NPC must match.
        var byCode = dialogues.ToDictionary(d => d.File.DialogueCode, d => d.File, StringComparer.Ordinal);
        foreach (var (source, quest) in quests)
        {
            foreach (var element in quest.Steps)
            {
                var step = ContentStepTypes.Read(element);
                if (step?.Content?.DialogueCode is not { } code || !byCode.TryGetValue(code, out var d)) continue;
                if (d.QuestCode != quest.QuestCode) issues.Add(new(source, $"step {step.Id}: dialogue {code} belongs to {d.QuestCode ?? "no quest"}."));
                if (step.Content.NpcCode != d.NpcCode) issues.Add(new(source, $"step {step.Id}: npcCode must be {d.NpcCode} (the dialogue's NPC)."));
            }
        }

        return (issues, catalog with { Npcs = npcCodes, Dialogues = dialogueCodes });
    }

    private static bool NpcCodePattern(string code) =>
        code.Length is > 0 and <= 30 && code.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_');

    private static bool DialogueCodePattern(string code) =>
        code.Length is > 4 and <= 40 && code.StartsWith("DLG-", StringComparison.Ordinal)
        && code.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-');
}

/// <summary>
/// MVP2 M2.2: the words taught by LearnVocabulary steps become entries of the Vocabulary bank, so a passed
/// vocabulary step puts them into the player's review deck (matched by lower-case word, as the recorder does).
/// </summary>
public static class QuestVocabulary
{
    public sealed record Entry(string LanguageCode, string Word, string MeaningTh, string? Example, string Level, string Category);

    public static (IReadOnlyList<Entry> Words, IReadOnlyList<ContentIssue> Issues) Collect(IReadOnlyList<(string Source, QuestContentFile File)> quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        var words = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var issues = new List<ContentIssue>();
        foreach (var (source, quest) in quests.OrderBy(q => q.File.CefrReference, StringComparer.Ordinal).ThenBy(q => q.File.QuestCode, StringComparer.Ordinal))
        {
            foreach (var element in quest.Steps)
            {
                var step = ContentStepTypes.Read(element);
                if (step?.StoredType != "Vocabulary" || step.Content?.Words is not { } list) continue;
                foreach (var w in list)
                {
                    var key = (w.Word ?? string.Empty).Trim().ToLowerInvariant();
                    if (key.Length is 0 or > 60 || (w.MeaningTh ?? string.Empty).Length > 150 || (w.Example ?? string.Empty).Length > 200)
                    {
                        issues.Add(new(source, $"step {step.Id}: word '{w.Word}' must be 1-60 characters (meaning ≤150, example ≤200)."));
                        continue;
                    }

                    // The same word may be taught again; the first meaning (lowest level) is the one stored.
                    if (words.ContainsKey(key)) continue;

                    var zone = quest.ZoneCode.Length == 0 ? "General" : quest.ZoneCode[0] + quest.ZoneCode[1..].ToLowerInvariant();
                    words[key] = new Entry(quest.LanguageCode, key, w.MeaningTh!.Trim(), string.IsNullOrWhiteSpace(w.Example) ? null : w.Example.Trim(), quest.CefrReference, zone);
                }
            }
        }

        return ([.. words.Values], issues);
    }
}
