using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// MVP2 M2.1 quest engine over HTTP: step-key submits, MatchVocabulary / ArrangeSentence / Listening / Writing,
/// prerequisites that unlock the next quest, the learning path and MVP1 code compatibility.
/// </summary>
public sealed class QuestEngineV2EndpointTests : IDisposable
{
    private const string Hello = "A1-HOME-001";
    private const string Routine = "A1-HOME-002"; // M2.2: My Family follows Hello
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Detail_shows_the_new_fields_and_no_answers()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var json = await client.GetStringAsync($"/api/v1/quests/{Hello}", Ct);
            var detail = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{Hello}", Ct);

            foreach (var secret in new[] { "correctOptionId", "requiredConcepts", "acceptedAnswers", "sampleAnswer", "\"sentence\"", "\"pairs\"" })
            {
                Assert.DoesNotContain(secret, json, StringComparison.OrdinalIgnoreCase);
            }

            Assert.Equal(["meet-sam", "greeting-words", "match-greetings", "arrange-intro", "introduce-yourself", "roleplay"], detail!.Steps.Select(s => s.StepKey));
            Assert.Equal(["Dialogue", "Vocabulary", "MatchVocabulary", "ArrangeSentence", "Speaking", "RolePlay"], detail.Steps.Select(s => s.StepType));
            Assert.Equal(3, detail.Objectives.Count);
            Assert.Equal("FRIEND_SAM", detail.Scenario!.NpcCode);
            Assert.Equal((5, 70, false), (detail.EstimatedMinutes, detail.PassScore, detail.IsCheckpoint));

            var match = detail.Steps[2];
            Assert.Equal(["p1", "p2", "p3", "p4"], match.MatchLeft.Select(o => o.Id));
            Assert.Equal(["r1", "r2", "r3", "r4"], match.MatchRight.Select(o => o.Id)); // ids say nothing about the pairs
            Assert.Equal(5, detail.Steps[3].Tiles.Count); // "Hi, my name is Sam."

            // The shuffle is the same on every request, so a refresh does not reorder the screen.
            var again = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{Hello}", Ct);
            Assert.Equal(detail.Steps[3].Tiles.Select(t => t.Text), again!.Steps[3].Tiles.Select(t => t.Text));
        }
    }

    [Fact]
    public async Task Mvp1_codes_still_resolve_to_the_renamed_quests()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var byLegacy = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/HOME-001", Ct);
            Assert.Equal(Hello, byLegacy!.QuestCode);
            var coffee = await client.GetFromJsonAsync<QuestDetailDto>("/api/v1/quests/CITY-001", Ct);
            Assert.Equal("A1-CITY-001", coffee!.QuestCode);
        }
    }

    [Fact]
    public async Task Playing_hello_by_step_keys_unlocks_the_routine_quest()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var locked = await client.PostAsync($"/api/v1/quests/{Routine}/start", null, Ct);
            Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
            Assert.Contains(Hello, await locked.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal); // names what is missing
            var routine = await client.GetFromJsonAsync<QuestDetailDto>($"/api/v1/quests/{Routine}", Ct);
            Assert.Equal("Locked", routine!.Status);
            Assert.Equal([Hello], routine.MissingPrerequisites);

            var detail = await Post<QuestDetailDto>(client, $"/api/v1/quests/{Hello}/start");
            Assert.True((await Submit(client, Hello, "meet-sam", new SubmitStepRequest(true, null, null))).Passed);
            Assert.True((await Submit(client, Hello, "greeting-words", new SubmitStepRequest(true, null, null))).Passed);

            // Match: pair the meanings by text (the client sees only shuffled r-ids).
            var meanings = new Dictionary<string, string>
            {
                ["p1"] = "ยินดีที่ได้รู้จัก", ["p2"] = "คุณมาจากที่ไหน", ["p3"] = "ฉันมาจากประเทศไทย", ["p4"] = "แล้วเจอกันนะ",
            };
            var right = detail.Steps[2].MatchRight.ToDictionary(o => o.Text, o => o.Id);
            var swapped = new[] { $"p1:{right[meanings["p2"]]}", $"p2:{right[meanings["p1"]]}", $"p3:{right[meanings["p3"]]}", $"p4:{right[meanings["p4"]]}" };
            var half = await Submit(client, Hello, "match-greetings", new SubmitStepRequest(null, null, null, Matches: swapped));
            Assert.False(half.Passed);
            Assert.Equal(50, half.Score);
            var matched = await Submit(client, Hello, "match-greetings",
                new SubmitStepRequest(null, null, null, Matches: [.. meanings.Select(m => $"{m.Key}:{right[m.Value]}")]));
            Assert.True(matched.Passed);
            Assert.Equal(100, matched.Score);

            // Arrange: put the tiles in sentence order.
            var used = new HashSet<string>();
            var order = "Hi, my name is Sam.".Split(' ')
                .Select(w => detail.Steps[3].Tiles.First(t => t.Text == w && used.Add(t.Id)).Id).ToList();
            var arranged = await Submit(client, Hello, "arrange-intro", new SubmitStepRequest(null, null, null, Order: order));
            Assert.True(arranged.Passed);
            Assert.Equal("Hi, my name is Sam.", arranged.SampleAnswer);

            // Speaking (text fallback): a paraphrase with every idea passes; dimension scores come back.
            var missing = await Submit(client, Hello, "introduce-yourself", new SubmitStepRequest(null, null, "Hello, I'm Oum."));
            Assert.False(missing.Passed);
            Assert.Contains("บอกว่ามาจากไหน", missing.FeedbackTh, StringComparison.Ordinal);
            var spoken = await Submit(client, Hello, "introduce-yourself", new SubmitStepRequest(null, null, "Hey! I am Ploy and I come from Chiang Mai."));
            Assert.True(spoken.Passed);
            Assert.Contains(spoken.Dimensions, d => d.Name == "meaning");

            // M2.2: the words of the vocabulary step are in the bank now, so they entered the review deck.
            var progress = await client.GetFromJsonAsync<LanguageQuest.Application.Learning.LearningProgressDto>("/api/v1/learning/progress", Ct);
            Assert.Equal(4, progress!.Vocabulary.Learned); // neighbor, nice to meet you, where are you from?, welcome

            Assert.False(spoken.CanComplete); // the role-play comes last now
            await QuestPlayer.PassRolePlayAsync(client, Hello, Ct);
            var done = await Post<QuestCompletionDto>(client, $"/api/v1/quests/{Hello}/complete");
            Assert.False(done.AlreadyCompleted);
            Assert.Equal(80, done.Score); // 2 mistakes (match, speaking)
            Assert.Equal((50, 10), (done.RewardExp, done.RewardCoins));

            var started = await Post<QuestDetailDto>(client, $"/api/v1/quests/{Routine}/start");
            Assert.Equal("InProgress", started.Status);
            var stepNotFound = await client.PostAsJsonAsync($"/api/v1/quests/{Routine}/steps/no-such-step/submit", new SubmitStepRequest(true, null, null), Ct);
            Assert.Equal(HttpStatusCode.NotFound, stepNotFound.StatusCode);

            var listen = started.Steps.Single(s => s.StepType == "Listening");
            Assert.False(string.IsNullOrWhiteSpace(listen.Transcript)); // text until audio exists
            Assert.Equal("audio/a1/home-002-anna-family", listen.StimulusKey);
            Assert.Equal("DLG-A1-HOME-002-FAMILY", started.Steps[0].DialogueCode); // content dialogue with its own NPC
            Assert.Equal("FAMILY_ANNA", started.Steps[0].NpcCode);
        }
    }

    [Fact]
    public async Task Path_groups_quests_by_level_with_status_and_missing_prerequisites()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var path = await client.GetFromJsonAsync<QuestPathDto>("/api/v1/quests/path", Ct);

            Assert.Equal(["A1", "A2", "B1", "B2", "C1"], path!.Levels.Select(l => l.LevelCode)); // the whole path, even before content exists
            Assert.Equal((0, 10), (path.Levels[4].Completed, path.Levels[4].Total)); // C1 (M2.6)
            var a1 = path.Levels[0];
            Assert.Equal((0, 14), (a1.Completed, a1.Total));
            Assert.Equal(["A1-HOME-001", "A1-HOME-002", "A1-HOME-003", "A1-HOME-004", "A1-HOME-005", "A1-SCHOOL-001", "A1-SCHOOL-002", "A1-SCHOOL-003",
                "A1-CITY-001", "A1-CITY-002", "A1-CITY-003", "A1-CITY-004", "A1-TRAVEL-001", "A1-TRAVEL-002"], a1.Quests.Select(q => q.QuestCode));
            Assert.True(a1.Quests.Single(q => q.QuestCode == "A1-CITY-004").IsCheckpoint); // world order, then zone order
            var hello = a1.Quests.Single(q => q.QuestCode == Hello);
            Assert.Equal(("Available", true, 6), (hello.Status, hello.Playable, hello.StepCount));
            var routine = a1.Quests.Single(q => q.QuestCode == Routine);
            Assert.Equal("Locked", routine.Status);
            Assert.Equal([Hello], routine.MissingPrerequisites);
            var report = path.Levels.Single(l => l.LevelCode == "B1").Quests.Single(q => q.QuestCode == "B1-OFFICE-001");
            Assert.Equal((true, 7), (report.Playable, report.StepCount)); // M2.4: the B1 stubs are real quests now
            Assert.Equal(["A2-TRAVEL-003"], report.MissingPrerequisites);
            Assert.Equal((0, 14), (path.Levels[1].Completed, path.Levels[1].Total)); // A2 incl. its checkpoint
            Assert.All(path.Levels.Single(l => l.LevelCode == "B1").Quests, q => Assert.Equal("Locked", q.Status));

            using var anonymous = _factory.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/quests/path", Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task Catalog_list_marks_quests_with_unmet_prerequisites_as_locked()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var home = await client.GetFromJsonAsync<List<QuestSummaryDto>>("/api/v1/quests?zoneCode=HOME", Ct);

            Assert.Equal((Hello, "Available"), (home![0].QuestCode, home[0].Status));
            Assert.All(home.Skip(1), q => Assert.Equal("Locked", q.Status)); // the HOME chain opens one quest at a time
        }
    }

    private static async Task<StepResultDto> Submit(HttpClient client, string quest, string stepKey, SubmitStepRequest request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/quests/{quest}/steps/{stepKey}/submit", request, Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<StepResultDto>(Ct))!;
    }

    private static async Task<T> Post<T>(HttpClient client, string url)
    {
        var response = await client.PostAsync(url, null, Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }
}
