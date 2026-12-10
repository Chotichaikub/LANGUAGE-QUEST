using System.Text;
using System.Text.Json;
using LanguageQuest.Client.Ai;

namespace LanguageQuest.Api.Tests;

/// <summary>Phase 7 contract: free-talk requests written like JsonUtility (empty strings, every field) and responses read into Unity DTOs.</summary>
public sealed class FreeTalkClientContractTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonUtilityLike = new() { IncludeFields = true, PropertyNameCaseInsensitive = false };

    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Free_talk_screen_can_be_driven_by_the_unity_dtos()
    {
        using var anonymous = _factory.CreateClient();
        var status = Read<AiStatusData>(await anonymous.GetStringAsync("/api/v1/ai/status", Ct));
        Assert.False(FreeTalkFlow.ShowMicButton(status));
        Assert.Equal("โหมดออฟไลน์ (NPC ตอบตามบท)", FreeTalkFlow.ModeText(status));

        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var start = await Send(client, FreeTalkFlow.StartRequest());
            Assert.Equal("greet", start.nodeId);
            Assert.Equal("Mia", start.npcName);
            Assert.Contains("ลองพูด เช่น", FreeTalkFlow.HintText(start), StringComparison.Ordinal);

            var lost = await Send(client, FreeTalkFlow.AnswerRequest(start, "banana"));
            Assert.Equal("poor", FreeTalkFlow.Quality(lost));
            Assert.Equal("greet", lost.nodeId);

            var next = await Send(client, FreeTalkFlow.AnswerRequest(lost, "I'd like a latte, please"));
            Assert.Equal(("size", "best"), (next.nodeId, FreeTalkFlow.Quality(next)));
            Assert.Contains("เหลือ 198", FreeTalkFlow.Prompt(next, status), StringComparison.Ordinal);
        }
    }

    private static async Task<NpcChatResponseData> Send(HttpClient client, NpcChatRequestData request)
    {
        var json = JsonSerializer.Serialize(request, JsonUtilityLike);
        var response = await client.PostAsync("/api/v1/npcs/BARISTA/chat", new StringContent(json, Encoding.UTF8, "application/json"), Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.IsSuccessStatusCode, body);
        return Read<NpcChatResponseData>(body);
    }

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonUtilityLike)!;
}
