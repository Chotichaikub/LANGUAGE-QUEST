using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LanguageQuest.Application.Quests;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Learning;

namespace LanguageQuest.Api.Tests;

/// <summary>Phase 6 contract: review / progress / recommendations JSON read into the Unity client's DTOs (JsonUtility-style).</summary>
public sealed class LearningClientContractTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonUtilityLike = new() { IncludeFields = true, PropertyNameCaseInsensitive = false };

    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Review_and_progress_screens_can_be_built_from_the_api()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            (await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct)).EnsureSuccessStatusCode();
            (await client.PostAsJsonAsync("/api/v1/quests/CITY-001/steps/1/submit", new SubmitStepRequest(true, null, null), Ct)).EnsureSuccessStatusCode();
            (await client.PostAsJsonAsync("/api/v1/quests/CITY-001/steps/2/submit", new SubmitStepRequest(true, null, null), Ct)).EnsureSuccessStatusCode();

            var queue = Read<ReviewQueueData>(await client.GetStringAsync("/api/v1/learning/review?limit=10", Ct));
            Assert.Equal(5, queue.dueCount);
            Assert.False(string.IsNullOrEmpty(queue.nextDueAt));
            var item = queue.items[0];
            Assert.Equal(4, item.options.Length);

            // Body written the way JsonUtility writes it.
            var answer = JsonSerializer.Serialize(new ReviewAnswerData { vocabularyId = item.vocabularyId, chosenVocabularyId = item.vocabularyId }, JsonUtilityLike);
            var response = await client.PostAsync("/api/v1/learning/review", new StringContent(answer, Encoding.UTF8, "application/json"), Ct);
            var result = Read<ReviewResultData>(await response.Content.ReadAsStringAsync(Ct));
            Assert.True(result.correct);
            Assert.Contains(result.meaningTh, LearningFlow.ReviewFeedback(result), StringComparison.Ordinal);
            Assert.NotEqual(string.Empty, LearningFlow.LocalTime(result.nextReviewAt));

            var progress = Read<LearningProgressData>(await client.GetStringAsync("/api/v1/learning/progress", Ct));
            Assert.Equal(new[] { "Listening", "Speaking", "Reading", "Writing", "Vocabulary", "Grammar", "Pragmatics" }, progress.skills.Select(s => s.skill)); // M2.3
            Assert.Contains("ความเหมาะสมในการสื่อสาร", LearningFlow.SkillsText(progress), StringComparison.Ordinal);
            Assert.Equal(5, progress.vocabulary.learned);
            Assert.Equal(4, progress.vocabulary.due);
            Assert.Contains("การฟัง", LearningFlow.SkillsText(progress), StringComparison.Ordinal);

            var recs = Read<RecommendationListData>(ApiJson.WrapArray(await client.GetStringAsync("/api/v1/learning/recommendations", Ct)));
            Assert.Equal("Review", recs.items[0].kind);
            Assert.Contains(recs.items, r => r.kind == "Quest" && r.questCode == "A1-CITY-001"); // in progress: finish it
            Assert.Contains("ทำเควสต์ที่ค้างไว้ให้จบ", LearningFlow.SummaryText(progress, recs.items), StringComparison.Ordinal);
        }
    }

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonUtilityLike)!;
}
