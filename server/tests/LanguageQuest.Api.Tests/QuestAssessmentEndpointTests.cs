using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// MVP2 M2.3 over HTTP: a try below the pass score fails (no reward), can be retried from step 1, every try is
/// kept in the attempt history, results come with dimensions / tips / model answers, and the A1 checkpoint gates A2.
/// </summary>
public sealed class QuestAssessmentEndpointTests : IDisposable
{
    private const string Coffee = "A1-CITY-001";
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task A_try_below_the_pass_score_fails_without_reward_and_can_be_retried()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await Post<QuestDetailDto>(client, $"/api/v1/quests/{Coffee}/start");
            await Submit(client, 1, new SubmitStepRequest(true, null, null));
            await Submit(client, 2, new SubmitStepRequest(true, null, null));
            foreach (var wrong in new[] { "a", "c", "a" })
            {
                Assert.False((await Submit(client, 3, new SubmitStepRequest(null, wrong, null))).Passed);
            }

            await Submit(client, 3, new SubmitStepRequest(null, "b", null));
            Assert.False((await Submit(client, 4, new SubmitStepRequest(null, null, "A large coffee."))).Passed);
            await Submit(client, 4, new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"));
            await QuestPlayer.PassRolePlayAsync(client, Coffee, Ct);

            // 4 mistakes → 60 < 70: failed, no reward, the assessment explains why.
            var failed = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{Coffee}/complete");
            Assert.Equal(("Failed", false, 60, 70, 1), (failed.Status, failed.Passed, failed.Score, failed.PassScore, failed.AttemptNumber));
            Assert.Equal((0, 0), (failed.RewardExp, failed.RewardCoins));
            Assert.Contains(failed.Dimensions, d => d.Name == "reading" && d.Score == 0); // first try of the question was wrong
            Assert.NotEmpty(failed.TipsTh);
            var review = Assert.Single(failed.Review, r => r.StepOrder == 3);
            Assert.Equal("Can I have a small latte, please?", review.ModelAnswer);
            var me = await client.GetFromJsonAsync<PlayerProfileDto>("/api/v1/players/me", Ct);
            Assert.Equal((0, 0), (me!.TotalExp, me.Coins));

            // Retried "complete": same result, nothing written twice. Submitting needs a new start.
            var again = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{Coffee}/complete");
            Assert.Equal(("Failed", 1, 60), (again.Status, again.AttemptNumber, again.Score));
            await AssertProblem(client, $"/api/v1/quests/{Coffee}/steps/1/submit", new SubmitStepRequest(true, null, null), HttpStatusCode.Conflict, "quest_failed");
            var listed = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{Coffee}", Ct);
            Assert.Equal("Failed", listed!.Status);

            // Second try from step 1, without mistakes: passes, reward once.
            var restarted = await Post<QuestDetailDto>(client, $"/api/v1/quests/{Coffee}/start");
            Assert.Equal(("InProgress", 1, 0), (restarted.Status, restarted.CurrentStepOrder, restarted.MistakeCount));
            await Submit(client, 1, new SubmitStepRequest(true, null, null));
            await Submit(client, 2, new SubmitStepRequest(true, null, null));
            await Submit(client, 3, new SubmitStepRequest(null, "b", null));
            await Submit(client, 4, new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"));
            await QuestPlayer.PassRolePlayAsync(client, Coffee, Ct);
            var passed = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{Coffee}/complete");
            Assert.Equal(("Completed", true, 100, 2, 50), (passed.Status, passed.Passed, passed.Score, passed.AttemptNumber, passed.RewardExp));
            Assert.Empty(passed.Review);
            Assert.Contains(passed.StrengthsTh, s => s.Contains("ความสุภาพ", StringComparison.Ordinal));

            // The history keeps both tries (auditable).
            var attempts = await client.GetFromJsonAsync<List<QuestAttemptDto>>($"/api/v1/quests/{Coffee}/attempts", Ct);
            Assert.Equal([(1, false, 60, 4), (2, true, 100, 0)], attempts!.Select(a => (a.AttemptNumber, a.Passed, a.Score, a.MistakeCount)));
            Assert.All(attempts!, a => Assert.True(a.FinishedAt >= a.StartedAt));
        }
    }

    [Fact]
    public async Task Attempts_need_a_token_and_a_known_quest()
    {
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/quests/{Coffee}/attempts", Ct)).StatusCode);

        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/quests/NOPE-999/attempts", Ct)).StatusCode);
            Assert.Empty((await client.GetFromJsonAsync<List<QuestAttemptDto>>($"/api/v1/quests/{Coffee}/attempts", Ct))!);
        }
    }

    [Fact]
    public async Task The_a1_checkpoint_gates_the_a2_level()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var path = await client.GetFromJsonAsync<QuestPathDto>("/api/v1/quests/path", Ct);
            var checkpoint = path!.Levels[0].Quests.Single(q => q.QuestCode == "A1-CITY-004");
            Assert.True(checkpoint.IsCheckpoint);
            Assert.Equal(["A1-HOME-005", "A1-SCHOOL-002", "A1-TRAVEL-002"], checkpoint.MissingPrerequisites.Order());

            var detail = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/A1-CITY-004", Ct);
            Assert.Equal(75, detail!.PassScore);

            // Every A2 entry quest needs the A1 checkpoint (MVP2 §6/§7: levels open by checkpoint, not EXP).
            foreach (var entry in new[] { "A2-HOME-001", "A2-SCHOOL-001", "A2-CITY-001", "A2-TRAVEL-001" })
            {
                var quest = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{entry}", Ct);
                Assert.Contains("A1-CITY-004", quest!.Prerequisites);
            }

            var b1 = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/B1-OFFICE-001", Ct);
            Assert.Equal(["A2-TRAVEL-003"], b1!.Prerequisites);
        }
    }

    [Fact]
    public async Task The_b1_and_b2_checkpoints_gate_the_next_level()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var path = await client.GetFromJsonAsync<QuestPathDto>("/api/v1/quests/path", Ct);
            var b1 = path!.Levels.Single(l => l.LevelCode == "B1");
            var b2 = path.Levels.Single(l => l.LevelCode == "B2");
            Assert.Equal((0, 13, 0, 11), (b1.Completed, b1.Total, b2.Completed, b2.Total));
            Assert.All(b1.Quests.Concat(b2.Quests), q => Assert.Equal(("Locked", true), (q.Status, q.Playable)));

            // B1 checkpoint closes every B1 branch; its pass score is 75 like the A-level checkpoints.
            var b1Checkpoint = b1.Quests.Single(q => q.IsCheckpoint);
            Assert.Equal("B1-OFFICE-004", b1Checkpoint.QuestCode);
            var b1Detail = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/B1-OFFICE-004", Ct);
            Assert.Equal(75, b1Detail!.PassScore);
            Assert.Equal(["B1-CAREER-002", "B1-HOME-001", "B1-OFFICE-003", "B1-TRAVEL-002"], b1Detail.Prerequisites.Order());

            foreach (var entry in new[] { "B1-HOME-001", "B1-SCHOOL-001", "B1-CITY-001", "B1-OFFICE-001" })
                Assert.Equal(["A2-TRAVEL-003"], (await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{entry}", Ct))!.Prerequisites);
            foreach (var entry in new[] { "B2-OFFICE-001", "B2-BIZ-001", "B2-CAREER-001", "B2-TRAVEL-001" })
                Assert.Equal(["B1-OFFICE-004"], (await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{entry}", Ct))!.Prerequisites);

            var b2Detail = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/B2-BIZ-004", Ct);
            Assert.True(b2Detail!.IsCheckpoint);
            Assert.Equal(75, b2Detail.PassScore);
            Assert.Equal(["B2-BIZ-003", "B2-CAREER-002", "B2-OFFICE-004", "B2-TRAVEL-001"], b2Detail.Prerequisites.Order());

            // Locked quests cannot be started early.
            await AssertProblem(client, "/api/v1/quests/B2-BIZ-002/start", null, HttpStatusCode.Conflict, "quest_locked");
        }
    }

    [Fact]
    public async Task The_b2_checkpoint_gates_c1_and_the_capstone_closes_the_path()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var path = await client.GetFromJsonAsync<QuestPathDto>("/api/v1/quests/path", Ct);
            var c1 = path!.Levels.Single(l => l.LevelCode == "C1");
            Assert.Equal((0, 10), (c1.Completed, c1.Total));
            Assert.All(c1.Quests, q => Assert.Equal(("Locked", true), (q.Status, q.Playable)));

            foreach (var entry in new[] { "C1-OFFICE-001", "C1-BIZ-001", "C1-CAREER-001", "C1-SCHOOL-001", "C1-HOME-001" })
                Assert.Equal(["B2-BIZ-004"], (await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{entry}", Ct))!.Prerequisites);

            var capstone = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/C1-BIZ-004", Ct);
            Assert.True(capstone!.IsCheckpoint);
            Assert.Equal(75, capstone.PassScore);
            Assert.Equal(["C1-BIZ-003", "C1-CAREER-002", "C1-HOME-001", "C1-OFFICE-002", "C1-SCHOOL-001"], capstone.Prerequisites.Order());

            // Every C1 quest ends with a free role-play.
            foreach (var quest in c1.Quests)
            {
                var detail = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{quest.QuestCode}", Ct);
                Assert.Equal("RolePlay", detail!.Steps[^1].StepType);
                Assert.Equal(3, detail.Steps[^1].TurnCount);
            }
        }
    }

    private static async Task<StepResultDto> Submit(HttpClient client, int step, SubmitStepRequest request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/quests/{Coffee}/steps/{step}/submit", request, Ct);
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
