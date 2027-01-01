using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Api.Errors;
using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// Phase 8B QA scenarios (handoff §15): save/restore, duplicate requests after a lost response (network
/// interruption), and API failure. Earlier phases test each rule; these follow a player through them.
/// </summary>
public sealed class QaScenarioTests
{
    private const string Password = "Passw0rd!2026";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Progress_is_saved_on_the_server_and_restored_after_signing_in_again()
    {
        using var factory = new ApiFactory();
        const string email = "restore@example.com";

        // Session 1: register, start the quest, pass two steps, then the game is closed.
        using (var first = factory.CreateClient())
        {
            (await first.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(email, Password, "Restore"), Ct)).EnsureSuccessStatusCode();
            await SignIn(first, email);
            (await first.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
            await Submit(first, 1, new SubmitStepRequest(true, null, null));
            await Submit(first, 2, new SubmitStepRequest(true, null, null));
        }

        // Session 2 (new client, new token): the quest continues at step 3; finish it.
        using (var second = factory.CreateClient())
        {
            await SignIn(second, email);
            var detail = (await second.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/CITY-001", Ct))!;
            Assert.Equal(("InProgress", 3), (detail.Status, detail.CurrentStepOrder));
            await Submit(second, 3, new SubmitStepRequest(null, "b", null));
            await Submit(second, 4, new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"));
            await QuestPlayer.PassRolePlayAsync(second, "CITY-001", Ct);
            (await second.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct)).EnsureSuccessStatusCode();
        }

        // Session 3: everything is still there.
        using var third = factory.CreateClient();
        await SignIn(third, email);
        var dashboard = (await third.GetFromJsonAsync<DashboardDto>("/api/v1/players/me/dashboard", Ct))!;
        Assert.Equal(("Restore", 80, 10), (dashboard.CharacterName, (int)dashboard.Player.TotalExp, (int)dashboard.Player.Coins));
        Assert.Equal((1, 5, 2), (dashboard.QuestsCompleted, dashboard.WordsLearned, dashboard.AchievementsEarned));
        var quest = (await third.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/CITY-001", Ct))!;
        Assert.Equal("Completed", quest.Status);
        var progress = (await third.GetFromJsonAsync<LearningProgressDto>("/api/v1/learning/progress", Ct))!;
        Assert.Equal(5, progress.Vocabulary.Learned);
    }

    [Fact]
    public async Task Requests_repeated_after_a_lost_response_change_nothing_twice()
    {
        using var factory = new ApiFactory();
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            // Every action is sent twice, as a client would after a timeout with no response.
            for (int i = 0; i < 2; i++) (await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
            SubmitStepRequest[] answers =
            [
                new(true, null, null), new(true, null, null), new(null, "b", null), new(null, null, "Can I have a large coffee to go, please?"),
            ];
            for (int step = 1; step <= answers.Length; step++)
            {
                var a = await Submit(client, step, answers[step - 1]);
                var b = await Submit(client, step, answers[step - 1]);
                Assert.True(a.Passed && b.AlreadyPassed);
            }

            var done = await Complete(client);
            var again = await Complete(client);
            Assert.False(done.AlreadyCompleted);
            Assert.True(again.AlreadyCompleted);
            Assert.Empty(again.NewAchievements);
            Assert.Equal(done.Player, again.Player);

            var me = (await client.GetFromJsonAsync<DashboardDto>("/api/v1/players/me/dashboard", Ct))!;
            Assert.Equal(80, me.Player.TotalExp); // 50 quest + 20 + 10 achievements, once each
            Assert.Equal(2, me.AchievementsEarned);
        }

        // A duplicate registration (double click) is refused, the first account is untouched.
        using var anonymous = factory.CreateClient();
        var register = new RegisterRequest("double@example.com", Password, "Double");
        Assert.Equal(HttpStatusCode.Created, (await anonymous.PostAsJsonAsync("/api/v1/auth/register", register, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await anonymous.PostAsJsonAsync("/api/v1/auth/register", register, Ct)).StatusCode);
        await SignIn(anonymous, "double@example.com");
    }

    [Fact]
    public async Task Database_failures_return_503_service_unavailable_with_retry_after_and_no_details()
    {
        using var factory = new ApiFactory(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IAchievementService, FailingAchievementService>()));
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var response = await client.GetAsync("/api/v1/achievements", Ct);
            var body = await response.Content.ReadAsStringAsync(Ct);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal(TimeSpan.FromSeconds(TransientFailureExceptionHandler.RetryAfterSeconds), response.Headers.RetryAfter!.Delta);
            Assert.Contains("\"code\":\"service_unavailable\"", body, StringComparison.Ordinal);
            Assert.DoesNotContain("sql-server-01", body, StringComparison.Ordinal);
            Assert.DoesNotContain("FailingAchievementService", body, StringComparison.Ordinal);

            // Other endpoints keep working.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/learning/progress", Ct)).StatusCode);
        }
    }

    [Theory]
    [InlineData(typeof(TimeoutException), true)]
    [InlineData(typeof(FakeDbException), true)]
    [InlineData(typeof(InvalidOperationException), false)]
    [InlineData(typeof(ArgumentException), false)]
    public void Transient_failures_are_recognised_also_when_wrapped(Type type, bool transient)
    {
        var inner = (Exception)Activator.CreateInstance(type, "x")!;
        Assert.Equal(transient, TransientFailureExceptionHandler.IsTransient(inner));
        Assert.Equal(transient, TransientFailureExceptionHandler.IsTransient(new InvalidOperationException("wrapper", inner)));
    }

    private static async Task SignIn(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password), Ct);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.AccessToken);
    }

    private static async Task<StepResultDto> Submit(HttpClient client, int step, SubmitStepRequest request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/quests/CITY-001/steps/{step}/submit", request, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StepResultDto>(Ct))!;
    }

    private static async Task<QuestCompletionDto> Complete(HttpClient client)
    {
        var current = (await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/CITY-001", Ct))!;
        if (current.Status == "InProgress" && current.CurrentStepOrder == current.Steps.Count) await QuestPlayer.PassRolePlayAsync(client, "CITY-001", Ct);
        var response = await client.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<QuestCompletionDto>(Ct))!;
    }

    public sealed class FakeDbException(string message) : DbException(message);

    private sealed class FailingAchievementService : IAchievementService
    {
        public Task<AchievementEvaluation> EvaluateAsync(Guid playerId, CancellationToken cancellationToken) =>
            Task.FromResult(AchievementEvaluation.None);

        public Task<Result<IReadOnlyList<AchievementDto>>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("query failed", new FakeDbException("network error talking to sql-server-01"));

        public Task<Result<DashboardDto>> GetDashboardAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new TimeoutException("sql-server-01 timed out");
    }
}
