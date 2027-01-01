using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Tests;

public sealed class QuestEngineEndpointTests : IDisposable
{
    private const string OrderCoffee = "A1-CITY-001"; // MVP2 code; the MVP1 code CITY-001 still resolves (LegacyCode)
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Quest_endpoints_require_a_token()
    {
        using var anonymous = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/quests/{OrderCoffee}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/v1/quests/{OrderCoffee}/start", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/v1/quests/{OrderCoffee}/complete", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Detail_lists_steps_without_answers()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var json = await client.GetStringAsync($"/api/v1/quests/{OrderCoffee}", Ct);
            var detail = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/5", Ct); // id works too

            Assert.DoesNotContain("correctOptionId", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("expectedPhrases", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("sampleAnswer", json, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Available", detail!.Status);
            Assert.Equal(0, detail.CurrentStepOrder);
            Assert.Equal(new[] { "Dialogue", "Vocabulary", "MultipleChoice", "Speaking", "RolePlay" }, detail.Steps.Select(s => s.StepType));
            Assert.Equal("DLG-CITY-001-ORDER", detail.Steps[0].DialogueCode);
            Assert.Equal(5, detail.Steps[1].Words.Count);
            Assert.Equal(3, detail.Steps[2].Options.Count);
            Assert.True(detail.Steps[3].AllowTextFallback);
        }
    }

    [Fact]
    public async Task Full_order_coffee_flow_grants_the_reward_exactly_once()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var started = await Post<QuestDetailDto>(client, $"/api/v1/quests/{OrderCoffee}/start");
            Assert.Equal("InProgress", started.Status);
            Assert.Equal(1, started.CurrentStepOrder);

            // Starting again (retried request) is harmless.
            Assert.Equal(1, (await Post<QuestDetailDto>(client, $"/api/v1/quests/{OrderCoffee}/start")).CurrentStepOrder);

            // Steps must be done in order.
            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/steps/2/submit", new SubmitStepRequest(true, null, null), HttpStatusCode.Conflict, "step_out_of_order");

            var s1 = await Submit(client, 1, new SubmitStepRequest(true, null, null));
            Assert.True(s1.Passed);
            Assert.Equal(2, s1.CurrentStepOrder);

            // Retried submit of a passed step: success, nothing changes.
            var retry = await Submit(client, 1, new SubmitStepRequest(true, null, null));
            Assert.True(retry.AlreadyPassed);
            Assert.Equal(2, retry.CurrentStepOrder);

            Assert.True((await Submit(client, 2, new SubmitStepRequest(true, null, null))).Passed);

            var wrong = await Submit(client, 3, new SubmitStepRequest(null, "a", null));
            Assert.False(wrong.Passed);
            Assert.Equal(1, wrong.MistakeCount);
            Assert.Equal(3, wrong.CurrentStepOrder);

            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/steps/3/submit", new SubmitStepRequest(null, "zzz", null), HttpStatusCode.BadRequest, "validation");
            Assert.True((await Submit(client, 3, new SubmitStepRequest(null, "b", null))).Passed);

            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/complete", null, HttpStatusCode.Conflict, "steps_incomplete");

            var missing = await Submit(client, 4, new SubmitStepRequest(null, null, "A large coffee to go."));
            Assert.False(missing.Passed);
            Assert.Contains("please", missing.FeedbackTh, StringComparison.Ordinal);

            var spoken = await Submit(client, 4, new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"));
            Assert.True(spoken.Passed);
            Assert.False(spoken.CanComplete); // the closing role-play is still to do
            Assert.Equal("Can I have a large coffee to go, please?", spoken.SampleAnswer);
            await QuestPlayer.PassRolePlayAsync(client, OrderCoffee, Ct);

            var done = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{OrderCoffee}/complete");
            Assert.False(done.AlreadyCompleted);
            Assert.Equal(80, done.Score); // 2 mistakes
            Assert.Equal(50, done.RewardExp);
            Assert.Equal(10, done.RewardCoins);
            // Phase 8: the completion also unlocks FIRST_QUEST (+20) and WORDS_5 (+10, five words learned).
            Assert.Equal(["FIRST_QUEST", "WORDS_5"], done.NewAchievements.Select(a => a.Code));
            Assert.Equal(80, done.Player.TotalExp);
            Assert.Equal(10, done.Player.Coins);
            Assert.Equal(1, done.Player.PlayerLevel);
            Assert.Equal(100, done.Player.ExpForNextLevel);

            // Duplicate completion (e.g. network retry): same answer, no second reward.
            var again = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{OrderCoffee}/complete");
            Assert.True(again.AlreadyCompleted);
            Assert.Equal(50, again.RewardExp);
            Assert.Equal(80, again.Player.TotalExp);
            Assert.Empty(again.NewAchievements);

            var me = await client.GetFromJsonAsync<PlayerProfileDto>("/api/v1/players/me", Ct);
            Assert.Equal(80, me!.TotalExp);
            Assert.Equal(10, me.Coins);
            Assert.Equal(100, me.ExpForNextLevel);

            var list = await client.GetFromJsonAsync<List<QuestSummaryDto>>("/api/v1/quests?zoneCode=CITY", Ct);
            Assert.Equal("Completed", list!.Single(q => q.QuestCode == OrderCoffee).Status);

            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/start", null, HttpStatusCode.Conflict, "quest_already_completed");
            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/steps/4/submit", new SubmitStepRequest(null, null, "x"), HttpStatusCode.Conflict, "quest_already_completed");
        }
    }

    [Fact]
    public async Task Rules_for_locked_unknown_and_not_started_quests()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await AssertProblem(client, "/api/v1/quests/OFFICE-001/start", null, HttpStatusCode.Conflict, "quest_locked"); // legacy code of A2-OFFICE-001
            await AssertProblem(client, "/api/v1/quests/A1-HOME-003/start", null, HttpStatusCode.Conflict, "quest_locked"); // prerequisite A1-HOME-002 not completed
            await AssertProblem(client, "/api/v1/quests/NOPE-999/start", null, HttpStatusCode.NotFound, "quest_not_found");
            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/complete", null, HttpStatusCode.Conflict, "quest_not_started");
            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/steps/1/submit", new SubmitStepRequest(true, null, null), HttpStatusCode.Conflict, "quest_not_started");
            await AssertProblem(client, "/api/v1/quests/B1-OFFICE-001/start", null, HttpStatusCode.Conflict, "quest_locked"); // planned and locked: the lock is reported first

            await Post<QuestDetailDto>(client, $"/api/v1/quests/{OrderCoffee}/start");
            await AssertProblem(client, $"/api/v1/quests/{OrderCoffee}/steps/9/submit", new SubmitStepRequest(true, null, null), HttpStatusCode.NotFound, "step_not_found");
        }
    }

    [Fact]
    public async Task Progress_is_per_player()
    {
        var (first, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        var (second, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (first)
        using (second)
        {
            await Post<QuestDetailDto>(first, $"/api/v1/quests/{OrderCoffee}/start");
            await Submit(first, 1, new SubmitStepRequest(true, null, null));

            var other = await second.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{OrderCoffee}", Ct);
            Assert.Equal("Available", other!.Status);
            Assert.Equal(0, other.CurrentStepOrder);
        }
    }

    private static async Task<StepResultDto> Submit(HttpClient client, int step, SubmitStepRequest request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/quests/{OrderCoffee}/steps/{step}/submit", request, Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<StepResultDto>(Ct))!;
    }

    private static async Task<T> Post<T>(HttpClient client, string url)
    {
        var response = await client.PostAsync(url, null, Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private static async Task AssertProblem(HttpClient client, string url, object? body, HttpStatusCode status, string code)
    {
        var response = body is null ? await client.PostAsync(url, null, Ct) : await client.PostAsJsonAsync(url, body, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status == response.StatusCode, $"{url}: expected {status}, got {response.StatusCode}: {text}");
        Assert.Contains(code, text, StringComparison.Ordinal);
    }
}
