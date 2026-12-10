using System.Text.Json;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// Reads real API responses into the Unity client's DTO classes (linked from the Unity project) the way
/// JsonUtility does — public fields, exact (case-sensitive) names — and plays every seeded dialogue to the end.
/// Catches contract drift between server and client in CI, without Unity.
/// </summary>
public sealed class UnityClientContractTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonUtilityLike = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = false,
    };

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public UnityClientContractTests() => _client = _factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Npc_list_reads_into_the_client_wrapper()
    {
        var body = await _client.GetStringAsync("/api/v1/npcs", Ct);
        var list = JsonSerializer.Deserialize<NpcListData>(ApiJson.WrapArray(body), JsonUtilityLike);

        Assert.NotNull(list?.items);
        var barista = Assert.Single(list.items, n => n.npcCode == "BARISTA");
        Assert.Equal("Mia", barista.displayName);
        Assert.Equal("CITY_COFFEE_SHOP", barista.locationCode);
        Assert.Equal("DLG-CITY-001-ORDER", barista.defaultDialogueCode);
    }

    [Theory]
    [InlineData("DLG-HOME-001-HELLO")]
    [InlineData("DLG-CITY-001-ORDER")]
    public async Task Seeded_dialogue_plays_to_the_end_in_the_client_runner(string code)
    {
        var body = await _client.GetStringAsync($"/api/v1/dialogues/{code}", Ct);
        var data = AsJsonUtilityWouldRead(JsonSerializer.Deserialize<DialogueData>(body, JsonUtilityLike));

        Assert.NotNull(data);
        Assert.Equal(code, data.dialogueCode);
        Assert.False(string.IsNullOrEmpty(data.npcName));

        // Path 1: always the first "best" answer.
        var runner = new DialogueRunner(data);
        runner.Start();
        int steps = 0;
        while (runner.State != DialogueRunner.Phase.Finished)
        {
            Assert.True(++steps < 100, "dialogue did not finish");
            if (runner.State == DialogueRunner.Phase.AwaitingChoice)
            {
                runner.Choose(runner.Current.choices.First(c => c.quality == DialogueRunner.Best).id);
                Assert.False(string.IsNullOrEmpty(runner.LastChoice!.feedbackTh));
            }
            else
            {
                runner.Continue();
            }
        }

        Assert.True(runner.BestCount >= 2);
        Assert.Equal(0, runner.PoorCount);

        // Path 2: every poor answer is a retry of the same question with feedback.
        var retry = new DialogueRunner(data);
        retry.Start();
        var poor = retry.Current.choices.FirstOrDefault(c => c.quality == DialogueRunner.Poor);
        if (poor is not null)
        {
            retry.Choose(poor.id);
            Assert.True(retry.LastChoiceIsRetry);
        }
    }

    /// <summary>
    /// JsonUtility never yields null for string or array fields: JSON null / missing become "" / empty.
    /// Apply the same to the System.Text.Json result so the runner is tested on what Unity really produces.
    /// </summary>
    private static DialogueData? AsJsonUtilityWouldRead(DialogueData? data)
    {
        if (data is null)
        {
            return null;
        }

        data.nodes ??= [];
        foreach (var node in data.nodes)
        {
            node.next ??= string.Empty;
            node.hintTh ??= string.Empty;
            node.translationTh ??= string.Empty;
            node.choices ??= [];
            foreach (var choice in node.choices)
            {
                choice.translationTh ??= string.Empty;
                choice.feedbackTh ??= string.Empty;
            }
        }

        data.questCode ??= string.Empty;
        return data;
    }
}
