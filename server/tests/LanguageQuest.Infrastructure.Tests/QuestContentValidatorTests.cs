using System.Text.Json.Nodes;
using LanguageQuest.Application.Content;
using LanguageQuest.Infrastructure.Content;

namespace LanguageQuest.Infrastructure.Tests;

/// <summary>
/// MVP2 M2.1 content validation (§11). The first test is the CI gate for the repository's content/ folder:
/// a broken quest file fails the build before it can reach a database.
/// </summary>
public sealed class QuestContentValidatorTests
{
    /// <summary>What the seed data provides (the importer reads the same from the database).</summary>
    private static readonly ContentCatalog Catalog = new(
        new HashSet<string>(StringComparer.Ordinal) { "en" },
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME_HOUSE"] = "HOME",
            ["SCHOOL_CLASSROOM"] = "SCHOOL",
            ["CITY_COFFEE_SHOP"] = "CITY",
            ["CITY_STORE"] = "CITY",
            ["CITY_STREET"] = "CITY",
            ["OFFICE_WORKSPACE"] = "OFFICE",
            ["OFFICE_MEETING_ROOM"] = "OFFICE",
            ["CITY_RESTAURANT"] = "CITY",
            ["TRAVEL_AIRPORT"] = "TRAVEL",
            ["TRAVEL_HOTEL"] = "TRAVEL",
            ["TRAVEL_TOUR_DESK"] = "TRAVEL",
            ["CAREER_CENTER"] = "CAREER",
            ["CAREER_INTERVIEW_ROOM"] = "CAREER",
            ["BUSINESS_CLIENT_OFFICE"] = "BUSINESS",
            ["BUSINESS_VENDOR_OFFICE"] = "BUSINESS",
            ["SCHOOL_LIBRARY"] = "SCHOOL",
            ["COMMUNITY_CLINIC"] = "COMMUNITY",
            ["COMMUNITY_BANK"] = "COMMUNITY",
            ["COMMUNITY_POST_OFFICE"] = "COMMUNITY",
        },
        new HashSet<string>(StringComparer.Ordinal) { "FRIEND_SAM", "BARISTA" },
        new HashSet<string>(StringComparer.Ordinal) { "DLG-HOME-001-HELLO", "DLG-CITY-001-ORDER" });

    private static string Root => ContentImporter.DefaultPath(AppContext.BaseDirectory);

    [Fact]
    public void Repository_content_is_valid()
    {
        var (files, errors) = ContentImporter.ReadFiles(Root);
        var (npcs, dialogues, worldErrors) = ContentImporter.ReadWorldFiles(Root);

        Assert.Empty(errors);
        Assert.Empty(worldErrors);
        var quests = files.Select(f => (f.Source, f.File)).ToList();
        var (worldIssues, catalog) = WorldContentValidator.Validate(npcs, dialogues, quests, Catalog);
        var issues = worldIssues.Concat(QuestContentValidator.Validate(quests, catalog)).Concat(QuestVocabulary.Collect(quests).Issues).ToList();
        Assert.True(issues.Count == 0, string.Join(Environment.NewLine, issues));

        // The whole MVP2 catalogue A1–C1 is playable (M2.6) + the library and Community Services quests (world expansion).
        Assert.Equal(62, files.Count);
        Assert.All(files, f => Assert.Equal("RolePlay", f.File.Steps[^1].GetProperty("type").GetString())); // every quest ends with a role-play
        Assert.All(files, f => Assert.False(f.File.IsPlanned, f.File.QuestCode));
        Assert.Equal(["A1-CITY-004", "A2-TRAVEL-003", "B1-OFFICE-004", "B2-BIZ-004", "C1-BIZ-004"], files.Where(f => f.File.IsCheckpoint).Select(f => f.File.QuestCode).Order());
        Assert.All(files.Where(f => f.File.IsCheckpoint), f => Assert.Equal(75, f.File.EffectivePassScore));
        Assert.Equal(14, files.Count(f => f.File.CefrReference == "A1"));
        Assert.Equal(14, files.Count(f => f.File.CefrReference == "A2"));
        Assert.Equal(13, files.Count(f => f.File.CefrReference == "B1"));
        Assert.Equal(11, files.Count(f => f.File.CefrReference == "B2"));
        Assert.Equal(10, files.Count(f => f.File.CefrReference == "C1"));
        Assert.Equal(37, npcs!.Value.File.Npcs.Count);
        Assert.Equal(59, dialogues.Count);
        Assert.True(QuestVocabulary.Collect(quests).Words.Count >= 200);
    }

    [Fact]
    public void Every_ready_quest_is_reachable_from_the_start()
    {
        var (files, _) = ContentImporter.ReadFiles(Root);
        var byCode = files.ToDictionary(f => f.File.QuestCode, f => f.File);
        var done = new HashSet<string>();
        bool progress = true;
        while (progress)
        {
            progress = false;
            foreach (var q in byCode.Values.Where(q => !q.IsPlanned && !done.Contains(q.QuestCode) && q.Prerequisites.All(done.Contains)))
            {
                done.Add(q.QuestCode);
                progress = true;
            }
        }

        // Playing quests in prerequisite order unlocks every ready quest (no dead ends behind planned quests).
        Assert.Equal(byCode.Values.Where(q => !q.IsPlanned).Select(q => q.QuestCode).Order(), done.Order());
    }

    [Fact]
    public void Dialogues_must_reference_known_npcs_and_their_own_quest()
    {
        var (files, _) = ContentImporter.ReadFiles(Root);
        var quests = files.Select(f => (f.Source, f.File)).ToList();
        var bad = DialogueContentFile.Parse("""
            {"schemaVersion":1,"dialogueCode":"DLG-A1-HOME-002-FAMILY","npcCode":"NOBODY","questCode":"A1-HOME-001","levelCode":"Z9",
             "title":"x","sortOrder":1,"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{"id":"a","text":"Hi","quality":"great","next":"zz"}]}]}
            """).File!;

        var (issues, _) = WorldContentValidator.Validate(null, [("d.json", bad)], quests, Catalog);
        var text = string.Join(Environment.NewLine, issues);

        Assert.Contains("npcCode 'NOBODY' does not exist", text, StringComparison.Ordinal);
        Assert.Contains("levelCode 'Z9'", text, StringComparison.Ordinal);
        Assert.Contains("graph:", text, StringComparison.Ordinal);
        Assert.Contains("belongs to A1-HOME-001", text, StringComparison.Ordinal); // A1-HOME-002 uses this code
    }

    [Fact]
    public void Unknown_fields_are_rejected()
    {
        var node = Home001();
        node["titel"] = "typo";

        var (file, error) = QuestContentFile.Parse(node.ToJsonString());

        Assert.Null(file);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("questCode", "A1-HOME-1", "must look like A1-CITY-001")]
    [InlineData("questCode", "A2-HOME-001", "must start with its cefrReference")]
    [InlineData("cefrReference", "C2", "must be A1, A2, B1, B2 or C1")]
    [InlineData("zoneCode", "MOON", "is not an MVP2 zone")]
    [InlineData("locationCode", "CITY_STREET", "is in zone CITY, not HOME")]
    [InlineData("locationCode", "NOWHERE", "does not exist")]
    [InlineData("questType", "Puzzle", "questType 'Puzzle' is unknown")]
    [InlineData("languageCode", "fr", "unknown or inactive")]
    [InlineData("status", "draft", "must be 'ready' or 'planned'")]
    public void Bad_quest_fields_are_reported(string field, string value, string expected)
    {
        var node = Home001();
        node[field] = value;

        AssertIssue(expected, node);
    }

    [Fact]
    public void Missing_npc_dialogue_and_skill_are_reported()
    {
        var node = Home001();
        node["scenario"]!["npcCode"] = "GHOST";
        node["steps"]![0]!["dialogueCode"] = "DLG-NOPE";
        node["skills"]!.AsArray().Add("Dancing");

        var issues = Issues(node);

        Assert.Contains(issues, i => i.Contains("scenario.npcCode 'GHOST' does not exist", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("dialogueCode 'DLG-NOPE' does not exist", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("skills may only be", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("type", "Juggling", "type 'Juggling' is unknown")]
    [InlineData("type", "Reflection", "comes in a later MVP2 phase")]
    [InlineData("id", "Meet Sam", "lower-case words")]
    [InlineData("order", "7", "order must be 1")]
    public void Bad_steps_are_reported(string field, string value, string expected)
    {
        var node = Home001();
        node["steps"]![0]![field] = field == "order" ? JsonValue.Create(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)) : value;

        AssertIssue(expected, node);
    }

    [Fact]
    public void Free_text_samples_must_pass_their_own_rubric()
    {
        var node = Home001();
        var speak = node["steps"]![4]!;
        speak["sampleAnswer"] = "Good night.";
        speak["acceptedAnswers"]!.AsArray().Add("Bye.");

        var issues = Issues(node);

        Assert.Contains(issues, i => i.Contains("sampleAnswer does not pass its own rubric", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("accepted answer \"Bye.\" does not pass", StringComparison.Ordinal));
    }

    [Fact]
    public void Match_and_arrange_have_size_limits()
    {
        var node = Home001();
        var pairs = node["steps"]![2]!["pairs"]!.AsArray();
        while (pairs.Count > 1) pairs.RemoveAt(0);
        node["steps"]![3]!["sentence"] = "Hi Sam.";

        var issues = Issues(node);

        Assert.Contains(issues, i => i.Contains("2-8 pairs are required", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("sentence must have 3-12 words", StringComparison.Ordinal));
    }

    [Fact]
    public void Planned_quests_must_not_have_steps_and_ready_quests_need_them()
    {
        var planned = Home001();
        planned["status"] = "planned";
        AssertIssue("planned quests have no steps", planned);

        var empty = Home001();
        empty["steps"] = new JsonArray();
        AssertIssue("ready quests need at least one step", empty);
    }

    [Fact]
    public void Duplicate_ids_and_codes_are_reported()
    {
        var a = Home001();
        var b = Home001();
        b["legacyCode"] = null;

        var issues = Issues(a, b);

        Assert.Contains(issues, i => i.Contains("questId 1 is used more than once", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("questCode A1-HOME-001 is used more than once", StringComparison.Ordinal));
    }

    [Fact]
    public void Prerequisites_must_exist_be_lower_or_equal_level_and_have_no_cycle()
    {
        var a = Home001();
        var b = Home001();
        b["questId"] = 99;
        b["questCode"] = "A1-HOME-099";
        b["legacyCode"] = null;
        b["prerequisites"] = new JsonArray("A1-HOME-001");
        a["prerequisites"] = new JsonArray("A1-HOME-099", "A1-HOME-404");

        var issues = Issues(a, b);
        Assert.Contains(issues, i => i.Contains("prerequisite A1-HOME-404 does not exist", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Contains("prerequisite cycle", StringComparison.Ordinal));

        var self = Home001();
        self["prerequisites"] = new JsonArray("A1-HOME-001");
        AssertIssue("a quest cannot require itself", self);

        var low = Home001();
        var high = Home001();
        high["questId"] = 98;
        high["questCode"] = "A2-HOME-001";
        high["cefrReference"] = "A2";
        high["legacyCode"] = null;
        low["prerequisites"] = new JsonArray("A2-HOME-001");
        Assert.Contains(Issues(low, high), i => i.Contains("is a higher level (A2)", StringComparison.Ordinal));
    }

    [Fact]
    public void Role_play_steps_need_a_fair_test_and_safe_text()
    {
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "en", "quests", "A1", "A1-HOME-002.json")))!.AsObject();
        var roleplay = node["steps"]!.AsArray().Last()!.AsObject();
        Assert.Equal("RolePlay", (string?)roleplay["type"]);
        Assert.DoesNotContain(Issues(node), i => i.Contains("turn", StringComparison.Ordinal)); // the real content is fine

        var turns = roleplay["turns"]!.AsArray();
        turns[0]!["choices"] = new JsonArray("He is my father.", "He's my dad."); // every choice passes: no test
        turns[1]!["choices"] = new JsonArray("I am ten years old.", "Yes, I do."); // no choice passes
        turns[2]!["sampleAnswer"] = "My email is kid@example.com";
        roleplay["npcCode"] = "NOBODY";
        var issues = string.Join("\n", Issues(node));

        Assert.Contains("turn who: at least one choice must not pass", issues, StringComparison.Ordinal);
        Assert.Contains("turn siblings: at least one choice must pass", issues, StringComparison.Ordinal);
        Assert.Contains("flagged by the safety guard", issues, StringComparison.Ordinal);
        Assert.Contains("npcCode 'NOBODY' does not exist", issues, StringComparison.Ordinal);

        roleplay["turns"] = new JsonArray(turns[0]!.DeepClone());
        Assert.Contains(Issues(node), i => i.Contains("2-6 turns are required", StringComparison.Ordinal));
    }

    private static JsonObject Home001() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "en", "quests", "A1", "A1-HOME-001.json")))!.AsObject();

    private static List<string> Issues(params JsonObject[] nodes)
    {
        var files = nodes.Select((n, i) =>
        {
            var (file, error) = QuestContentFile.Parse(n.ToJsonString());
            Assert.True(file is not null, error);
            return ($"file{i}.json", file!);
        }).ToList();
        return [.. QuestContentValidator.Validate(files, Catalog).Select(i => i.ToString())];
    }

    private static void AssertIssue(string expected, JsonObject node)
    {
        var issues = Issues(node);
        Assert.True(issues.Any(i => i.Contains(expected, StringComparison.Ordinal)),
            $"expected an issue containing \"{expected}\" but got:{Environment.NewLine}{string.Join(Environment.NewLine, issues)}");
    }
}
