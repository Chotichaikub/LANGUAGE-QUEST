using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Tests;

/// <summary>Phase 8: achievements (earned once, EXP from the backend) and the learning dashboard.</summary>
public sealed class AchievementEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Need_a_signed_in_player()
    {
        using var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/achievements", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/players/me/dashboard", Ct)).StatusCode);
    }

    [Fact]
    public async Task New_players_see_all_achievements_with_progress_and_an_empty_dashboard()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var list = (await client.GetFromJsonAsync<List<AchievementDto>>("/api/v1/achievements", Ct))!;
            Assert.Equal(["FIRST_QUEST", "WORDS_5", "REVIEW_10", "FREE_TALK_1", "LEVEL_2", "MASTER_1"], list.Select(a => a.Code));
            Assert.All(list, a => Assert.False(a.Earned));
            Assert.Equal(1, list.Single(a => a.Code == "LEVEL_2").Current); // level 1 of 2
            Assert.Equal("เควสต์แรก", list[0].NameTh);

            var dashboard = (await client.GetFromJsonAsync<DashboardDto>("/api/v1/players/me/dashboard", Ct))!;
            Assert.Equal("Test Player", dashboard.CharacterName);
            Assert.Equal((0, 0, 0, 0, 0, 6), (dashboard.QuestsCompleted, dashboard.WordsLearned, dashboard.ReviewsAnswered,
                dashboard.FreeTalksCompleted, dashboard.AchievementsEarned, dashboard.AchievementsTotal));
            Assert.True(dashboard.QuestsAvailable >= 1);
            Assert.Equal(0, dashboard.Player.TotalExp);
        }
    }

    [Fact]
    public async Task Quest_free_talk_and_reviews_unlock_achievements_once_and_cascade_to_level_2()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var done = await PlayOrderCoffee(client);
            Assert.Equal(["FIRST_QUEST", "WORDS_5"], done.NewAchievements.Select(a => a.Code));
            Assert.Equal(80, done.Player.TotalExp);

            // Free talk with Mia to the end: FREE_TALK_1 (+20) → 100 EXP → level 2 → LEVEL_2 (+10), in the same response.
            NpcChatResponse? last = null;
            string node = "greet";
            foreach (var line in new[] { "Can I have a latte, please?", "Small, please.", "To go, please.", "Here you are." })
            {
                var r = await client.PostAsJsonAsync("/api/v1/npcs/BARISTA/chat", new NpcChatRequest(line, node, null), Ct);
                last = (await r.Content.ReadFromJsonAsync<NpcChatResponse>(Ct))!;
                node = last.NodeId;
                if (!last.Ended) Assert.Empty(last.NewAchievements);
            }

            Assert.True(last!.Ended);
            Assert.Equal(["FREE_TALK_1", "LEVEL_2"], last.NewAchievements.Select(a => a.Code));

            // Ten reviews: REVIEW_10 on the tenth.
            var queue = (await client.GetFromJsonAsync<ReviewQueueDto>("/api/v1/learning/review?limit=1", Ct))!;
            var word = queue.Items[0].VocabularyId;
            ReviewResultDto? review = null;
            for (int i = 1; i <= 10; i++)
            {
                var r = await client.PostAsJsonAsync("/api/v1/learning/review", new ReviewAnswerRequest(word, word), Ct);
                review = (await r.Content.ReadFromJsonAsync<ReviewResultDto>(Ct))!;
                if (i < 10) Assert.Empty(review.NewAchievements);
            }

            Assert.Equal(["REVIEW_10"], review!.NewAchievements.Select(a => a.Code));

            var list = (await client.GetFromJsonAsync<List<AchievementDto>>("/api/v1/achievements", Ct))!;
            Assert.Equal(5, list.Count(a => a.Earned));
            Assert.All(list.Where(a => a.Earned), a => Assert.NotNull(a.EarnedAt));
            var dashboard = (await client.GetFromJsonAsync<DashboardDto>("/api/v1/players/me/dashboard", Ct))!;
            Assert.Equal((1, 5, 10, 1, 5), (dashboard.QuestsCompleted, dashboard.WordsLearned, dashboard.ReviewsAnswered, dashboard.FreeTalksCompleted, dashboard.AchievementsEarned));
            Assert.Equal(130, dashboard.Player.TotalExp); // 50 + 20 + 10 + 20 + 10 + 20
            Assert.Equal(2, dashboard.Player.PlayerLevel);

            // A second free talk or more reviews never pay again.
            var again = await client.PostAsJsonAsync("/api/v1/npcs/BARISTA/chat", new NpcChatRequest("Here you are.", "pay", null), Ct);
            Assert.Empty((await again.Content.ReadFromJsonAsync<NpcChatResponse>(Ct))!.NewAchievements);
            Assert.Equal(130, (await client.GetFromJsonAsync<DashboardDto>("/api/v1/players/me/dashboard", Ct))!.Player.TotalExp);
        }
    }

    private static async Task<QuestCompletionDto> PlayOrderCoffee(HttpClient client)
    {
        (await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
        var answers = new[]
        {
            new SubmitStepRequest(true, null, null),
            new SubmitStepRequest(true, null, null),
            new SubmitStepRequest(null, "b", null),
            new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"),
        };
        for (int i = 0; i < answers.Length; i++)
        {
            (await client.PostAsJsonAsync($"/api/v1/quests/CITY-001/steps/{i + 1}/submit", answers[i], Ct)).EnsureSuccessStatusCode();
        }

        await QuestPlayer.PassRolePlayAsync(client, "CITY-001", Ct);
        var response = await client.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct);
        return (await response.Content.ReadFromJsonAsync<QuestCompletionDto>(Ct))!;
    }
}
