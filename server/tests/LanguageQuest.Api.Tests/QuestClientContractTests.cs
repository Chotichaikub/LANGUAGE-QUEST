using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LanguageQuest.Application.Auth;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Quest;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// Phase 5 contract: the Unity client's auth/quest DTOs read real API responses, and request bodies written the
/// way JsonUtility writes them (every field, "" for empty strings, false for unset bools) are accepted.
/// </summary>
public sealed class QuestClientContractTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonUtilityLike = new() { IncludeFields = true, PropertyNameCaseInsensitive = false };

    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Login_response_signs_the_client_session_in()
    {
        using var client = _factory.CreateClient();
        var body = JsonUtilityBody(new RegisterRequestData { email = $"c-{Guid.NewGuid():N}@example.com", password = "Passw0rd!", displayName = "Client", characterName = "Client" });
        var response = await client.PostAsync("/api/v1/auth/register", body, Ct);
        var auth = JsonSerializer.Deserialize<AuthResponseData>(await response.Content.ReadAsStringAsync(Ct), JsonUtilityLike);

        Assert.True(response.IsSuccessStatusCode);
        Assert.False(string.IsNullOrEmpty(auth!.accessToken));
        try
        {
            Assert.True(AuthSession.SignIn(auth));
            Assert.True(AuthSession.IsLoggedIn);
        }
        finally
        {
            AuthSession.SignOut();
        }
    }

    [Fact]
    public async Task Problem_body_exposes_code_for_thai_messages()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsync("/api/v1/auth/login",
            JsonUtilityBody(new LoginRequestData { email = "nobody@example.com", password = "Wrong123!" }), Ct);
        var problem = JsonSerializer.Deserialize<ProblemData>(await response.Content.ReadAsStringAsync(Ct), JsonUtilityLike);

        Assert.Equal("invalid_credentials", problem!.code);
        Assert.Equal(401, problem.status);
        Assert.Equal("อีเมลหรือรหัสผ่านไม่ถูกต้อง", AuthMessages.ForProblem(401, problem.code));
    }

    [Fact]
    public async Task Order_coffee_can_be_played_with_client_dtos_and_jsonutility_bodies()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var quest = await Read<QuestDetailData>(await client.GetAsync("/api/v1/quests/CITY-001", Ct));
            Assert.Equal(QuestEntry.Offer, QuestFlow.Entry(quest));
            Assert.All(quest.steps, s => Assert.True(QuestFlow.IsSupported(s), s.stepType));
            Assert.Equal("DLG-CITY-001-ORDER", quest.steps[0].dialogueCode);

            quest = await Read<QuestDetailData>(await client.PostAsync("/api/v1/quests/CITY-001/start", null, Ct));
            Assert.Equal(QuestEntry.Resume, QuestFlow.Entry(quest));

            var answers = new[]
            {
                new SubmitStepData { completed = true, optionId = "", text = "" },
                new SubmitStepData { completed = true, optionId = "", text = "" },
                new SubmitStepData { completed = false, optionId = quest.steps[2].options[1].id, text = "" },
                new SubmitStepData { completed = false, optionId = "", text = "Can I have a large coffee to go, please?" },
            };

            for (int i = 0; i < answers.Length; i++)
            {
                var result = await Read<StepResultData>(await client.PostAsync($"/api/v1/quests/CITY-001/steps/{i + 1}/submit", JsonUtilityBody(answers[i]), Ct));
                Assert.True(result.passed, $"step {i + 1}: {result.feedbackTh}");
                Assert.Equal(i + 2, result.currentStepOrder);
            }

            var done = await Read<QuestCompletionData>(await client.PostAsync("/api/v1/quests/CITY-001/complete", null, Ct));
            Assert.Equal(100, done.score);
            Assert.Equal(80, done.player.totalExp); // 50 quest + FIRST_QUEST 20 + WORDS_5 10 (Phase 8)
            Assert.Contains("คะแนน 100/100", QuestFlow.ResultText(done), StringComparison.Ordinal);

            var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/players/me", Ct);
            var profile = JsonSerializer.Deserialize<PlayerProfileData>(me.GetRawText(), JsonUtilityLike);
            Assert.Equal(100, profile!.expForNextLevel);
            Assert.Equal(10, profile.coins);
        }
    }

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonSerializer.Deserialize<T>(text, JsonUtilityLike)!;
    }

    /// <summary>JsonUtility writes all public fields; null strings become "".</summary>
    private static StringContent JsonUtilityBody(object dto)
    {
        foreach (var field in dto.GetType().GetFields())
        {
            if (field.FieldType == typeof(string) && field.GetValue(dto) is null)
            {
                field.SetValue(dto, string.Empty);
            }
        }

        return new StringContent(JsonSerializer.Serialize(dto, dto.GetType(), JsonUtilityLike), Encoding.UTF8, "application/json");
    }
}
