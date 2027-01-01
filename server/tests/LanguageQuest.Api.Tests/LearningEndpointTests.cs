using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Tests;

public sealed class LearningEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Vocabulary_bank_is_public_and_filterable()
    {
        using var client = _factory.CreateClient();

        var all = await client.GetFromJsonAsync<List<VocabularyDto>>("/api/v1/vocabulary", Ct);
        var cafe = await client.GetFromJsonAsync<List<VocabularyDto>>("/api/v1/vocabulary?category=cafe&levelCode=A1", Ct);

        Assert.True(all!.Count > 100, $"{all.Count} words"); // 12 seeded + the words taught by A1–A2 quests (M2.2)
        Assert.Contains(all, v => v.Word == "passport" && v.MeaningTh == "หนังสือเดินทาง" && v.Category == "Travel" && v.LevelCode == "A1");
        Assert.Equal("ลาเต้ (กาแฟใส่นม)", all[0].MeaningTh);
        Assert.Equal("ลา-เต้", all[0].Pronunciation);
        Assert.All(cafe!, v => Assert.Equal("Cafe", v.Category));
        Assert.Contains(cafe!, v => v.Word == "to go");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/vocabulary?levelCode=Z9", Ct)).StatusCode);
    }

    [Fact]
    public async Task Vocabulary_text_has_no_ipa_symbols_the_ui_font_cannot_draw()
    {
        using var client = _factory.CreateClient();
        var all = await client.GetFromJsonAsync<List<VocabularyDto>>("/api/v1/vocabulary", Ct);

        // U+0250–U+02FF: IPA extensions and spacing modifiers (ɪ ː ɔ ...), missing from the Sarabun UI font.
        Assert.All(all!, v => Assert.DoesNotContain(
            (v.Word + v.Pronunciation + v.MeaningTh + v.ExampleSentence).ToCharArray(), c => c is >= '\u0250' and <= '\u02FF'));
    }

    [Fact]
    public async Task Learning_endpoints_require_a_token()
    {
        using var client = _factory.CreateClient();
        foreach (var url in new[] { "/api/v1/learning/review", "/api/v1/learning/progress", "/api/v1/learning/recommendations" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task New_player_has_no_progress_and_is_pointed_to_the_first_quest()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var progress = await client.GetFromJsonAsync<LearningProgressDto>("/api/v1/learning/progress", Ct);
            var queue = await client.GetFromJsonAsync<ReviewQueueDto>("/api/v1/learning/review", Ct);
            var recs = await client.GetFromJsonAsync<List<RecommendationDto>>("/api/v1/learning/recommendations", Ct);

            Assert.Equal(["Listening", "Speaking", "Reading", "Writing", "Vocabulary", "Grammar", "Pragmatics"], progress!.Skills.Select(s => s.Skill)); // M2.3
            Assert.All(progress.Skills, s => Assert.Equal(0, s.Attempts));
            Assert.Equal(new VocabularySummaryDto(0, 0, 0), progress.Vocabulary);
            Assert.Equal(4, progress.RecentMistakes.Count);
            Assert.Equal(0, queue!.DueCount);
            Assert.Null(queue.NextDueAt);
            // Playable and unlocked: A1-HOME-001 and A1-CITY-001 (A1-HOME-003 needs A1-HOME-001 first).
            Assert.Equal(["A1-HOME-001", "A1-CITY-001"], recs!.Select(r => r.QuestCode));
            Assert.All(recs!, r => Assert.Equal("Quest", r.Kind));
        }
    }

    [Fact]
    public async Task Quest_answers_feed_skills_mistakes_and_the_review_deck()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await PlayOrderCoffeeWithOneWrongAnswer(client);

            var progress = await client.GetFromJsonAsync<LearningProgressDto>("/api/v1/learning/progress", Ct);
            var skills = progress!.Skills.ToDictionary(s => s.Skill);
            Assert.Equal((100, 2), (skills["Listening"].Score, skills["Listening"].Attempts)); // dialogue + the closing role-play
            // M2.3: 7 skills measured from the rubric. Reading: dialogue 100, politeness question 0 then 100.
            Assert.Equal((67, 3), (skills["Reading"].Score, skills["Reading"].Attempts));
            Assert.Equal((100, 3), (skills["Vocabulary"].Score, skills["Vocabulary"].Attempts)); // vocabulary step + speaking rubric + role-play
            Assert.Equal((75, 4), (skills["Pragmatics"].Score, skills["Pragmatics"].Attempts)); // politeness 0, 100 + speaking "please" + role-play
            Assert.Equal(0, skills["Grammar"].Attempts);
            Assert.Equal((100, 2), (skills["Speaking"].Score, skills["Speaking"].Attempts)); // speaking step + role-play
            Assert.Equal(0, skills["Writing"].Attempts);
            Assert.Equal(new MistakeSummaryDto("Politeness", 1), progress.RecentMistakes[0]);
            Assert.Equal(new VocabularySummaryDto(5, 0, 5), progress.Vocabulary);

            var queue = await client.GetFromJsonAsync<ReviewQueueDto>("/api/v1/learning/review?limit=3", Ct);
            Assert.Equal(5, queue!.DueCount);
            Assert.Equal(3, queue.Items.Count);
            Assert.All(queue.Items, item =>
            {
                Assert.Equal(4, item.Options.Count);
                Assert.Contains(item.Options, o => o.VocabularyId == item.VocabularyId);
                Assert.Equal(4, item.Options.Select(o => o.MeaningTh).Distinct().Count());
            });

            var first = queue.Items[0];
            var right = await Review(client, first.VocabularyId, first.VocabularyId);
            Assert.True(right.Correct);
            Assert.Equal((2, 25), (right.Box, right.MasteryScore));
            Assert.InRange(right.NextReviewAt, DateTime.UtcNow.AddDays(2).AddMinutes(-5), DateTime.UtcNow.AddDays(2).AddMinutes(5));

            var second = queue.Items[1];
            var wrongOption = second.Options.First(o => o.VocabularyId != second.VocabularyId);
            var wrong = await Review(client, second.VocabularyId, wrongOption.VocabularyId);
            Assert.False(wrong.Correct);
            Assert.Equal(1, wrong.Box);
            Assert.False(string.IsNullOrEmpty(wrong.MeaningTh));

            progress = await client.GetFromJsonAsync<LearningProgressDto>("/api/v1/learning/progress", Ct);
            Assert.Equal(3, progress!.Vocabulary.Due);
            Assert.Equal(1, progress.RecentMistakes.Single(m => m.MistakeType == "Vocabulary").Count);

            var recs = await client.GetFromJsonAsync<List<RecommendationDto>>("/api/v1/learning/recommendations", Ct);
            var review = recs![0]; // the due review comes first; A1-CITY-001 is completed and no longer recommended
            Assert.Equal("Review", review.Kind);
            Assert.Contains("3", review.ReasonTh, StringComparison.Ordinal);
            Assert.DoesNotContain(recs, r => r.QuestCode == "A1-CITY-001");
        }
    }

    [Fact]
    public async Task Review_rejects_unknown_words_and_bad_input()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var notLearned = await client.PostAsJsonAsync("/api/v1/learning/review", new ReviewAnswerRequest(1, 1), Ct);
            Assert.Equal(HttpStatusCode.NotFound, notLearned.StatusCode);
            Assert.Contains("word_not_learned", await notLearned.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

            var invalid = await client.PostAsJsonAsync("/api/v1/learning/review", new ReviewAnswerRequest(0, 0), Ct);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    private static async Task PlayOrderCoffeeWithOneWrongAnswer(HttpClient client)
    {
        (await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
        var answers = new (int Step, SubmitStepRequest Body)[]
        {
            (1, new SubmitStepRequest(true, null, null)),
            (2, new SubmitStepRequest(true, null, null)),
            (3, new SubmitStepRequest(null, "a", null)), // wrong: "Give me latte." (Politeness)
            (3, new SubmitStepRequest(null, "b", null)),
            (4, new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?")),
        };
        foreach (var (step, body) in answers)
        {
            (await client.PostAsJsonAsync($"/api/v1/quests/CITY-001/steps/{step}/submit", body, Ct)).EnsureSuccessStatusCode();
        }

        await QuestPlayer.PassRolePlayAsync(client, "CITY-001", Ct);
        (await client.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct)).EnsureSuccessStatusCode();
    }

    private static async Task<ReviewResultDto> Review(HttpClient client, int vocabularyId, int chosen)
    {
        var response = await client.PostAsJsonAsync("/api/v1/learning/review", new ReviewAnswerRequest(vocabularyId, chosen), Ct);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<ReviewResultDto>(Ct))!;
    }
}
