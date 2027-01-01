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

            await QuestPlayer.PassRolePlayAsync(client, "CITY-001", Ct);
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

    [Fact]
    public async Task Hello_quest_can_be_played_from_the_board_with_client_dtos_and_sessions()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            // Board: path → level → item → detail.
            var path = await Read<QuestPathData>(await client.GetAsync("/api/v1/quests/path", Ct));
            var a1 = path.levels[0];
            Assert.Equal("A1   ผ่านแล้ว 0/14", QuestBoardFlow.LevelChoice(a1)); // every A1 quest is playable, incl. the checkpoint
            var item = a1.quests.Single(q => q.questCode == "A1-HOME-001");
            Assert.StartsWith("[พร้อม] Hello, Nice to Meet You", QuestBoardFlow.ItemChoice(item), StringComparison.Ordinal);
            Assert.Equal("[ล็อก]", QuestBoardFlow.StatusLabel(a1.quests.Single(q => q.questCode == "A1-HOME-002")));
            Assert.Equal("[ล็อก]", QuestBoardFlow.StatusLabel(path.levels.Single(l => l.levelCode == "B1").quests.Single(q => q.questCode == "B1-OFFICE-001")));

            var locked = await Read<QuestDetailData>(await client.GetAsync("/api/v1/quests/A1-HOME-002", Ct));
            Assert.Equal(BoardAction.Locked, QuestBoardFlow.Action(locked));
            Assert.Contains("ต้องผ่าน A1-HOME-001 ก่อน", QuestBoardFlow.DetailText(locked), StringComparison.Ordinal);

            var quest = await Read<QuestDetailData>(await client.PostAsync("/api/v1/quests/A1-HOME-001/start", null, Ct));
            Assert.All(quest.steps, s => Assert.True(QuestFlow.IsSupported(s), s.stepType));
            Assert.Contains("เป้าหมาย:", QuestBoardFlow.DetailText(quest), StringComparison.Ordinal);

            async Task<StepResultData> Submit(QuestStepData step, SubmitStepData answer) =>
                await Read<StepResultData>(await client.PostAsync($"/api/v1/quests/A1-HOME-001/steps/{step.stepKey}/submit", JsonUtilityBody(answer), Ct));

            Assert.True((await Submit(quest.steps[0], new SubmitStepData { completed = true })).passed);
            Assert.True((await Submit(quest.steps[1], new SubmitStepData { completed = true })).passed);

            // Match: the player picks meanings in the dialogue box, the session builds "leftId:rightId".
            var meaningOf = new Dictionary<string, string>
            {
                ["Nice to meet you."] = "ยินดีที่ได้รู้จัก", ["Where are you from?"] = "คุณมาจากที่ไหน",
                ["I'm from Thailand."] = "ฉันมาจากประเทศไทย", ["See you around."] = "แล้วเจอกันนะ",
            };
            var match = new MatchSession(quest.steps[2]);
            match.Choose(0);
            Assert.True(match.CanUndo);
            Assert.True(match.Choose(match.ChoiceTexts().Length - 1)); // undo
            while (!match.IsComplete)
            {
                Assert.True(match.Choose(Array.IndexOf(match.ChoiceTexts(), meaningOf[match.Current.text])));
            }
            var matched = await Submit(quest.steps[2], new SubmitStepData { matches = match.Answer() });
            Assert.True(matched.passed, matched.feedbackTh);
            Assert.Equal("คะแนน 100 · ทำภารกิจ 100 · คำศัพท์ 100", QuestFlow.ScoreText(matched));

            // Arrange: tap tiles in sentence order.
            var arrange = new ArrangeSession(quest.steps[3]);
            foreach (var word in "Hi, my name is Sam.".Split(' '))
            {
                Assert.True(arrange.Choose(Array.IndexOf(arrange.ChoiceTexts(), word)));
            }
            Assert.Equal("Hi, my name is Sam.", arrange.Sentence());
            Assert.True((await Submit(quest.steps[3], new SubmitStepData { order = arrange.Answer() })).passed);

            var spoken = await Submit(quest.steps[4], new SubmitStepData { text = "Hello, I'm Oum. I'm from Thailand." });
            Assert.True(spoken.passed, spoken.feedbackTh);
            Assert.Contains("ความหมาย", QuestFlow.ScoreText(spoken), StringComparison.Ordinal);

            await QuestPlayer.PassRolePlayAsync(client, "A1-HOME-001", Ct);
            var done = await Read<QuestCompletionData>(await client.PostAsync("/api/v1/quests/A1-HOME-001/complete", null, Ct));
            Assert.Equal(100, done.score);

            path = await Read<QuestPathData>(await client.GetAsync("/api/v1/quests/path", Ct));
            Assert.Equal("[ผ่านแล้ว]", QuestBoardFlow.StatusLabel(path.levels[0].quests.Single(q => q.questCode == "A1-HOME-001")));
            Assert.Equal("[พร้อม]", QuestBoardFlow.StatusLabel(path.levels[0].quests.Single(q => q.questCode == "A1-HOME-002")));
        }
    }

    [Fact]
    public async Task Role_play_can_be_played_with_client_dtos_and_unity_style_bodies()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await QuestPlayer.ReachRolePlayAsync(client, "A1-HOME-002", Ct);
            var quest = await Read<QuestDetailData>(await client.GetAsync("/api/v1/quests/A1-HOME-002", Ct));
            var step = QuestFlow.Step(quest, quest.currentStepOrder);
            Assert.Equal((QuestFlow.RolePlay, 3), (step.stepType, step.turnCount));
            Assert.True(QuestFlow.IsSupported(step));

            // JsonUtility writes "" for the unused stepKey: the current step is used.
            var turn = await Read<ConversationTurnData>(await client.PostAsync("/api/v1/ai/conversations",
                JsonUtilityBody(new StartConversationData { questCode = quest.questCode, stepKey = step.stepKey }), Ct));
            Assert.Equal(("start", "guided", 1, 3), (turn.outcome, turn.mode, turn.turn, turn.turnCount));
            var buttons = RolePlayFlow.ChoiceTexts(turn);
            Assert.Equal(4, buttons.Length); // 3 replies + type my own
            Assert.Equal(RolePlayFlow.TypeOwn, buttons[^1]);
            Assert.Contains("เลือกคำตอบหรือพิมพ์เอง", RolePlayFlow.HelpText(turn), StringComparison.Ordinal);

            var path = "/api/v1/ai/conversations/" + turn.conversationId + "/messages";
            var wrong = await Read<ConversationTurnData>(await client.PostAsync(path, JsonUtilityBody(new ConversationMessageData { text = "Yes, I am.", clientMessageId = "c-1" }), Ct));
            Assert.True(RolePlayFlow.ShowFeedback(wrong));
            Assert.Equal("ยังไม่ผ่าน ลองอีกครั้ง", RolePlayFlow.FeedbackTitle(wrong));
            foreach (var (text, id) in new[] { ("He is my father.", "c-2"), ("I have one brother and one sister.", "c-3"), ("She is a teacher.", "c-4") })
                turn = await Read<ConversationTurnData>(await client.PostAsync(path, JsonUtilityBody(new ConversationMessageData { text = text, clientMessageId = id }), Ct));
            Assert.True(turn.ended && turn.passed);
            Assert.StartsWith("คุยจบแล้ว ผ่านทุกประโยค!", RolePlayFlow.EndText(turn), StringComparison.Ordinal);

            var submit = new SubmitStepData { conversationId = turn.conversationId };
            var result = await Read<StepResultData>(await client.PostAsync($"/api/v1/quests/A1-HOME-002/steps/{step.stepKey}/submit", JsonUtilityBody(submit), Ct));
            Assert.True(result.passed && result.canComplete);
        }
    }

    [Fact]
    public async Task Account_can_be_deleted_with_the_unity_body()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var wrong = await client.PostAsync("/api/v1/players/me/delete", JsonUtilityBody(new DeleteAccountRequestData { password = "nope" }), Ct);
            Assert.Equal(401, (int)wrong.StatusCode);
            var ok = await client.PostAsync("/api/v1/players/me/delete", JsonUtilityBody(new DeleteAccountRequestData { password = "Passw0rd!" }), Ct);
            Assert.Equal(204, (int)ok.StatusCode);
            Assert.Equal("ลบบัญชีและข้อมูลทั้งหมดแล้ว", LanguageQuest.Client.Settings.GameSettings.DeleteResultTh((long)ok.StatusCode));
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
            else if (field.FieldType == typeof(string[]) && field.GetValue(dto) is null)
            {
                field.SetValue(dto, Array.Empty<string>()); // JsonUtility writes null arrays as []
            }
        }

        return new StringContent(JsonSerializer.Serialize(dto, dto.GetType(), JsonUtilityLike), Encoding.UTF8, "application/json");
    }
}
