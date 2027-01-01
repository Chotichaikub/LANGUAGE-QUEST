using System.Text.Json.Nodes;
using LanguageQuest.Infrastructure.Content;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// MVP2 M2.1 importer rules: idempotent by content hash, a changed file needs a higher contentVersion,
/// renames only through legacyCode, and one bad file means nothing is written.
/// Works on a temporary copy of content/ so the repository files are never touched.
/// </summary>
public sealed class ContentImporterTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lq-content-" + Guid.NewGuid().ToString("N"));

    public ContentImporterTests()
    {
        var source = ContentImporter.DefaultPath(AppContext.BaseDirectory);
        foreach (var file in Directory.EnumerateFiles(source, "*.json", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_root, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Home001Path => Path.Combine(_root, "en", "quests", "A1", "A1-HOME-001.json");

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Importing_the_same_content_again_changes_nothing()
    {
        var report = await ImportAsync();

        Assert.True(report.Succeeded, string.Join("; ", report.Errors));
        Assert.Equal((62, 0, 0, 62), (report.Files, report.Created, report.Updated, report.Unchanged));
    }

    [Fact]
    public async Task A_changed_file_needs_a_higher_content_version()
    {
        Edit(Home001Path, n => n["title"] = "Hello, Neighbor");

        var refused = await ImportAsync();
        Assert.False(refused.Succeeded);
        Assert.Contains(refused.Errors, e => e.Contains("contentVersion is still 2", StringComparison.Ordinal));
        Assert.Equal("Hello, Nice to Meet You", await TitleAsync(1));

        Edit(Home001Path, n => n["contentVersion"] = n["contentVersion"]!.GetValue<int>() + 1);
        var accepted = await ImportAsync();
        Assert.True(accepted.Succeeded, string.Join("; ", accepted.Errors));
        Assert.Equal((0, 1, 61), (accepted.Created, accepted.Updated, accepted.Unchanged));
        Assert.Equal("Hello, Neighbor", await TitleAsync(1));
    }

    [Fact]
    public async Task Steps_are_synced_by_order_and_new_quests_are_created()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = n["contentVersion"]!.GetValue<int>() + 1;
            var steps = n["steps"]!.AsArray();
            steps.RemoveAt(4); // drop the speaking step; the role-play moves up to order 5
            steps[4]!["order"] = 5;
        });
        var added = Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json");
        File.Copy(Home001Path, added);
        Edit(added, n =>
        {
            n["questId"] = 99;
            n["questCode"] = "A1-HOME-009";
            n.Remove("legacyCode");
            n["sortOrder"] = 9;
        });

        var report = await ImportAsync();

        Assert.True(report.Succeeded, string.Join("; ", report.Errors));
        Assert.Equal((1, 1), (report.Created, report.Updated));
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
        Assert.Equal(5, await db.QuestSteps.CountAsync(s => s.QuestId == 1, Ct)); // 6 steps incl. the role-play, minus speaking
        Assert.Equal("A1-HOME-009", (await db.Quests.SingleAsync(q => q.QuestId == 99, Ct)).QuestCode);
        Assert.Equal(5, await db.QuestSteps.CountAsync(s => s.QuestId == 99, Ct));
    }

    [Fact]
    public async Task A_quest_id_cannot_change_code_without_legacy_code()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = n["contentVersion"]!.GetValue<int>() + 1;
            n["legacyCode"] = null;
        });
        File.Move(Home001Path, Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json"));
        Edit(Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json"), n => n["questCode"] = "A1-HOME-009");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(_root, "en", "quests"), "*.json", SearchOption.AllDirectories))
        {
            Edit(file, n =>
            {
                if (n["prerequisites"]!.AsArray().Any(p => p!.GetValue<string>() == "A1-HOME-001"))
                {
                    n["prerequisites"] = new JsonArray("A1-HOME-009");
                }
            });
        }

        var report = await ImportAsync();

        Assert.False(report.Succeeded);
        Assert.Contains(report.Errors, e => e.Contains("set legacyCode to rename it", StringComparison.Ordinal));
    }

    [Fact]
    public async Task One_invalid_file_means_nothing_is_written()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = n["contentVersion"]!.GetValue<int>() + 1;
            n["title"] = "Should not be saved";
        });
        Edit(Path.Combine(_root, "en", "quests", "A1", "A1-HOME-003.json"), n => n["cefrReference"] = "Z9");

        var report = await ImportAsync();

        Assert.False(report.Succeeded);
        Assert.Contains(report.Errors, e => e.Contains("A1-HOME-003.json", StringComparison.Ordinal));
        Assert.Equal("Hello, Nice to Meet You", await TitleAsync(1));
    }

    [Fact]
    public async Task A_planned_quest_is_listed_but_cannot_be_started()
    {
        var planned = Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json");
        File.Copy(Path.Combine(_root, "en", "quests", "B1", "B1-OFFICE-001.json"), planned);
        Edit(planned, n =>
        {
            n["questId"] = 99;
            n["questCode"] = "A1-HOME-009";
            n.Remove("legacyCode");
            n["cefrReference"] = "A1";
            n["zoneCode"] = "HOME";
            n["locationCode"] = "HOME_HOUSE";
            n["prerequisites"] = new JsonArray();
            n["status"] = "planned"; // no B1 quest is planned any more (M2.4), so make one
            n["steps"] = new JsonArray();
        });
        Assert.True((await ImportAsync()).Succeeded);

        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var start = await client.PostAsync("/api/v1/quests/A1-HOME-009/start", null, Ct);
            Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, start.StatusCode);
            Assert.Contains("quest_unavailable", await start.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Npcs_dialogues_and_words_are_imported_and_stay_idempotent()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            Assert.Equal(37, await db.Npcs.CountAsync(Ct));
            Assert.Equal(61, await db.Dialogues.CountAsync(Ct)); // 2 seeded + 59 from content
            var family = await db.Dialogues.Include(d => d.Npc).SingleAsync(d => d.DialogueCode == "DLG-A1-HOME-002-FAMILY", Ct);
            Assert.Equal(("FAMILY_ANNA", 11), (family.Npc!.NpcCode, family.QuestId));
            Assert.True(await db.VocabularyEntries.AnyAsync(v => v.Word == "boarding pass", Ct));
        }

        // Renaming an NPC is applied in place; nothing is duplicated on re-import.
        var npcs = Path.Combine(_root, "en", "npcs.json");
        File.WriteAllText(npcs, File.ReadAllText(npcs).Replace("\"displayName\": \"Joe\"", "\"displayName\": \"Joey\"", StringComparison.Ordinal));
        Assert.True((await ImportAsync()).Succeeded);
        Assert.True((await ImportAsync()).Succeeded);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            Assert.Equal(37, await db.Npcs.CountAsync(Ct));
            Assert.Equal(61, await db.Dialogues.CountAsync(Ct));
            Assert.Equal("Joey", (await db.Npcs.SingleAsync(n => n.NpcCode == "LOCAL_JOE", Ct)).DisplayName);
        }
    }

    [Fact]
    public async Task File_name_must_match_the_quest_code()
    {
        File.Move(Home001Path, Path.Combine(_root, "en", "quests", "A1", "hello.json"));

        var report = await ImportAsync();

        Assert.Contains(report.Errors, e => e.Contains("file name must be A1-HOME-001.json", StringComparison.Ordinal));
    }

    private async Task<ContentImportReport> ImportAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ContentImporter>().ImportAsync(_root, Ct);
    }

    private async Task<string> TitleAsync(int questId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
        return (await db.Quests.AsNoTracking().SingleAsync(q => q.QuestId == questId, Ct)).Title;
    }

    private static void Edit(string path, Action<JsonObject> change)
    {
        var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(node);
        File.WriteAllText(path, node.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
