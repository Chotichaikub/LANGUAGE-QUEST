using System.Net.Http.Json;
using System.Text.Json;
using LanguageQuest.Application.Quests;
using LanguageQuest.Client.Achievements;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Quest;

namespace LanguageQuest.Api.Tests;

/// <summary>Phase 8 contract: achievements, dashboard and "newAchievements" read into the Unity DTOs (JsonUtility-style).</summary>
public sealed class AchievementClientContractTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonUtilityLike = new() { IncludeFields = true, PropertyNameCaseInsensitive = false };

    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Progress_dashboard_and_achievement_screens_can_be_built_from_the_api()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            (await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
            SubmitStepRequest[] answers =
            [
                new(true, null, null), new(true, null, null), new(null, "b", null), new(null, null, "Can I have a large coffee to go, please?"),
            ];
            for (int i = 0; i < answers.Length; i++)
            {
                (await client.PostAsJsonAsync($"/api/v1/quests/CITY-001/steps/{i + 1}/submit", answers[i], Ct)).EnsureSuccessStatusCode();
            }

            await QuestPlayer.PassRolePlayAsync(client, "CITY-001", Ct);
            var done = Read<QuestCompletionData>(await (await client.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct)).Content.ReadAsStringAsync(Ct));
            Assert.Equal(2, done.newAchievements.Length);
            Assert.Contains("ปลดล็อกความสำเร็จ: เควสต์แรก (+20 EXP) · นักสะสมคำศัพท์ (+10 EXP)", QuestFlow.ResultText(done), StringComparison.Ordinal);

            var dashboard = Read<DashboardData>(await client.GetStringAsync("/api/v1/players/me/dashboard", Ct));
            Assert.Equal(80, dashboard.player.totalExp);
            Assert.Contains("ความสำเร็จ 2/6", AchievementFlow.DashboardText(dashboard), StringComparison.Ordinal);

            var list = Read<AchievementListData>(ApiJson.WrapArray(await client.GetStringAsync("/api/v1/achievements", Ct)));
            Assert.Equal(6, list.items.Length);
            Assert.Equal(2, AchievementFlow.EarnedCount(list.items));
            Assert.StartsWith("[สำเร็จ] เควสต์แรก (+20 EXP)", AchievementFlow.ListText(list.items), StringComparison.Ordinal);
            Assert.Contains("[0/10] ขยันทบทวน", AchievementFlow.ListText(list.items), StringComparison.Ordinal);
        }
    }

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonUtilityLike)!;
}
