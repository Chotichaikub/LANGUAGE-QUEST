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
        Assert.Equal((10, 0, 0, 10), (report.Files, report.Created, report.Updated, report.Unchanged));
    }

    [Fact]
    public async Task A_changed_file_needs_a_higher_content_version()
    {
        Edit(Home001Path, n => n["title"] = "Hello, Neighbor");

        var refused = await ImportAsync();
        Assert.False(refused.Succeeded);
        Assert.Contains(refused.Errors, e => e.Contains("contentVersion is still 1", StringComparison.Ordinal));
        Assert.Equal("Hello, Nice to Meet You", await TitleAsync(1));

        Edit(Home001Path, n => n["contentVersion"] = 2);
        var accepted = await ImportAsync();
        Assert.True(accepted.Succeeded, string.Join("; ", accepted.Errors));
        Assert.Equal((0, 1, 9), (accepted.Created, accepted.Updated, accepted.Unchanged));
        Assert.Equal("Hello, Neighbor", await TitleAsync(1));
    }

    [Fact]
    public async Task Steps_are_synced_by_order_and_new_quests_are_created()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = 2;
            n["steps"]!.AsArray().RemoveAt(4); // drop the speaking step
        });
        var planned = Path.Combine(_root, "en", "quests", "A1", "A1-HOME-002.json");
        File.WriteAllText(planned, File.ReadAllText(Path.Combine(_root, "en", "quests", "A1", "A1-SCHOOL-001.json"))
            .Replace("\"questId\": 3", "\"questId\": 11", StringComparison.Ordinal)
            .Replace("A1-SCHOOL-001", "A1-HOME-002", StringComparison.Ordinal)
            .Replace("\"legacyCode\": \"SCHOOL-001\"", "\"legacyCode\": null", StringComparison.Ordinal)
            .Replace("SCHOOL_CLASSROOM", "HOME_HOUSE", StringComparison.Ordinal)
            .Replace("\"zoneCode\": \"SCHOOL\"", "\"zoneCode\": \"HOME\"", StringComparison.Ordinal));

        var report = await ImportAsync();

        Assert.True(report.Succeeded, string.Join("; ", report.Errors));
        Assert.Equal((1, 1), (report.Created, report.Updated));
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
        Assert.Equal(4, await db.QuestSteps.CountAsync(s => s.QuestId == 1, Ct));
        Assert.Equal("A1-HOME-002", (await db.Quests.SingleAsync(q => q.QuestId == 11, Ct)).QuestCode);
    }

    [Fact]
    public async Task A_quest_id_cannot_change_code_without_legacy_code()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = 2;
            n["legacyCode"] = null;
        });
        File.Move(Home001Path, Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json"));
        Edit(Path.Combine(_root, "en", "quests", "A1", "A1-HOME-009.json"), n => n["questCode"] = "A1-HOME-009");
        Edit(Path.Combine(_root, "en", "quests", "A1", "A1-HOME-003.json"), n => n["prerequisites"] = new JsonArray("A1-HOME-009"));

        var report = await ImportAsync();

        Assert.False(report.Succeeded);
        Assert.Contains(report.Errors, e => e.Contains("set legacyCode to rename it", StringComparison.Ordinal));
    }

    [Fact]
    public async Task One_invalid_file_means_nothing_is_written()
    {
        Edit(Home001Path, n =>
        {
            n["contentVersion"] = 2;
            n["title"] = "Should not be saved";
        });
        Edit(Path.Combine(_root, "en", "quests", "A1", "A1-HOME-003.json"), n => n["cefrReference"] = "Z9");

        var report = await ImportAsync();

        Assert.False(report.Succeeded);
        Assert.Contains(report.Errors, e => e.Contains("A1-HOME-003.json", StringComparison.Ordinal));
        Assert.Equal("Hello, Nice to Meet You", await TitleAsync(1));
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
