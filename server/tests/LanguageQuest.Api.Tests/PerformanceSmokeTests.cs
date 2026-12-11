using System.Diagnostics;
using System.Net.Http.Json;
using LanguageQuest.Application.Ai;
using Microsoft.AspNetCore.Hosting;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// MVP2 M2.7 performance smoke test: the busiest player endpoints stay fast with the full A1–C1 catalogue
/// (catches accidental N+1 queries or per-request content parsing). In-process, in-memory database: the numbers
/// are a regression guard, not a production benchmark.
/// </summary>
public sealed class PerformanceSmokeTests : IDisposable
{
    private const int Runs = 40;
    private const double BudgetMs = 250;
    private readonly ApiFactory _factory = new(b => b.UseSetting("Ai:PermitPerMinute", "1000"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Board_detail_progress_and_role_play_stay_within_budget()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await QuestPlayer.ReachRolePlayAsync(client, "A1-HOME-002", Ct);
            var report = new List<string>();
            foreach (var (name, call) in new (string, Func<Task<HttpResponseMessage>>)[]
            {
                ("GET /quests/path", () => client.GetAsync("/api/v1/quests/path", Ct)),
                ("GET /quests", () => client.GetAsync("/api/v1/quests", Ct)),
                ("GET /quests/{code}", () => client.GetAsync("/api/v1/quests/C1-BIZ-004", Ct)),
                ("GET /learning/progress", () => client.GetAsync("/api/v1/learning/progress", Ct)),
                ("POST /ai/conversations", () => client.PostAsJsonAsync("/api/v1/ai/conversations", new StartConversationRequest("A1-HOME-002", null), Ct)),
            })
            {
                var p95 = await P95Async(call);
                report.Add($"{name}: p95 {p95:0.0} ms");
                Assert.True(p95 < BudgetMs, $"{name} p95 {p95:0.0} ms > {BudgetMs} ms");
            }

            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(Environment.NewLine, report));
        }
    }

    private static async Task<double> P95Async(Func<Task<HttpResponseMessage>> call)
    {
        (await call()).EnsureSuccessStatusCode(); // warm-up
        var times = new List<double>(Runs);
        for (int i = 0; i < Runs; i++)
        {
            var watch = Stopwatch.StartNew();
            using var response = await call();
            watch.Stop();
            response.EnsureSuccessStatusCode();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }

        times.Sort();
        return times[(int)Math.Ceiling(0.95 * times.Count) - 1];
    }
}
