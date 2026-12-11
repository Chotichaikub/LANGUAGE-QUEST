using LanguageQuest.Client.Api;
using LanguageQuest.Client.Quest;

namespace LanguageQuest.Client.Tests;

public sealed class AuthSessionTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    public AuthSessionTests() => AuthSession.UtcNow = () => Now;

    public void Dispose()
    {
        AuthSession.SignOut();
        AuthSession.UtcNow = () => DateTime.UtcNow;
    }

    [Fact]
    public void Sign_in_keeps_the_token_until_shortly_before_expiry()
    {
        Assert.True(AuthSession.SignIn(new AuthResponseData
        {
            accessToken = "tok", expiresAtUtc = "2026-12-10T11:00:00+00:00", displayName = "Oum", playerId = "p1",
        }));

        Assert.True(AuthSession.IsLoggedIn);
        Assert.Equal("Oum", AuthSession.DisplayName);
        Assert.Equal(new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc), AuthSession.ExpiresAtUtc);

        AuthSession.UtcNow = () => new DateTime(2026, 12, 10, 10, 59, 40, DateTimeKind.Utc); // < 30 s left
        Assert.False(AuthSession.IsLoggedIn);
    }

    [Fact]
    public void Expiry_with_offset_is_converted_to_utc()
    {
        Assert.True(AuthSession.SignIn(new AuthResponseData { accessToken = "t", expiresAtUtc = "2026-12-10T18:00:00+07:00" }));
        Assert.Equal(new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc), AuthSession.ExpiresAtUtc);
    }

    [Theory]
    [InlineData(null, "2026-12-10T11:00:00Z")]
    [InlineData("", "2026-12-10T11:00:00Z")]
    [InlineData("tok", "not a date")]
    public void Bad_responses_do_not_sign_in(string? token, string expires)
    {
        Assert.False(AuthSession.SignIn(new AuthResponseData { accessToken = token, expiresAtUtc = expires }));
        Assert.False(AuthSession.IsLoggedIn);
    }

    [Fact]
    public void Sign_out_clears_everything()
    {
        AuthSession.SignIn(new AuthResponseData { accessToken = "tok", expiresAtUtc = "2026-12-10T11:00:00Z", displayName = "Oum" });
        AuthSession.SignOut();

        Assert.False(AuthSession.IsLoggedIn);
        Assert.Null(AuthSession.AccessToken);
        Assert.Null(AuthSession.DisplayName);
    }
}

public sealed class AuthMessagesTests
{
    [Theory]
    [InlineData(401, "invalid_credentials", "อีเมลหรือรหัสผ่านไม่ถูกต้อง")]
    [InlineData(409, "email_taken", "อีเมลนี้มีบัญชีอยู่แล้ว")]
    [InlineData(400, "validation_failed", "ข้อมูลไม่ถูกต้อง")]
    [InlineData(429, null, "ลองบ่อยเกินไป")]
    [InlineData(401, null, "เซสชันหมดอายุ")]
    [InlineData(0, null, "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้")]
    [InlineData(503, null, "เซิร์ฟเวอร์ไม่พร้อมชั่วคราว")]
    [InlineData(500, null, "เซิร์ฟเวอร์มีปัญหา")]
    [InlineData(418, null, "(418)")]
    public void Maps_problems_to_thai(long status, string? code, string expected) =>
        Assert.Contains(expected, AuthMessages.ForProblem(status, code), StringComparison.Ordinal);
}

public sealed class QuestFlowTests
{
    private static QuestDetailData Quest(string status, params QuestStepData[] steps) => new()
    {
        questCode = "CITY-001", title = "Order Coffee", status = status, rewardExp = 50, rewardCoins = 10, steps = steps,
    };

    private static QuestStepData Step(int order, string type, bool textFallback = false) =>
        new() { stepOrder = order, stepType = type, allowTextFallback = textFallback };

    [Theory]
    [InlineData("Available", QuestEntry.Offer)]
    [InlineData("InProgress", QuestEntry.Resume)]
    [InlineData("Completed", QuestEntry.AlreadyCompleted)]
    [InlineData("Locked", QuestEntry.Locked)]
    [InlineData("Failed", QuestEntry.Offer)] // M2.3: a failed quest is offered again (new try)
    [InlineData("", QuestEntry.Unavailable)]
    public void Entry_follows_the_server_status(string status, QuestEntry expected) =>
        Assert.Equal(expected, QuestFlow.Entry(Quest(status, Step(1, "Dialogue"))));

    [Fact]
    public void Quest_without_steps_or_data_is_unavailable()
    {
        Assert.Equal(QuestEntry.Unavailable, QuestFlow.Entry(Quest("Available")));
        Assert.Equal(QuestEntry.Unavailable, QuestFlow.Entry(null!));
    }

    [Fact]
    public void Steps_are_found_by_order()
    {
        var quest = Quest("InProgress", Step(1, "Dialogue"), Step(2, "Vocabulary"));

        Assert.Equal("Vocabulary", QuestFlow.Step(quest, 2)!.stepType);
        Assert.Null(QuestFlow.Step(quest, 3));
        Assert.Equal("ขั้นที่ 2/2", QuestFlow.StepLabel(quest, 2));
    }

    [Theory]
    [InlineData("Dialogue", false, true)]
    [InlineData("Vocabulary", false, true)]
    [InlineData("MultipleChoice", false, true)]
    [InlineData("Writing", false, true)]
    [InlineData("Speaking", true, true)]
    [InlineData("Speaking", false, false)]  // voice only: Phase 7
    [InlineData("Listening", false, false)] // Phase 6
    public void Supported_step_types(string type, bool textFallback, bool expected) =>
        Assert.Equal(expected, QuestFlow.IsSupported(Step(1, type, textFallback)));

    [Fact]
    public void Texts_for_vocabulary_rewards_and_results()
    {
        var vocab = new QuestStepData
        {
            words = [new VocabularyWordData { word = "latte", meaningTh = "ลาเต้", example = "A latte, please." }, new VocabularyWordData { word = "" }],
        };

        Assert.Equal("• latte  —  ลาเต้\n     \"A latte, please.\"", QuestFlow.VocabularyText(vocab));
        Assert.Equal("รางวัล 50 EXP · 10 Coins", QuestFlow.RewardText(50, 10));
        Assert.Equal("Lv 2   EXP 130/250   Coins 25", QuestFlow.StatsText(2, 130, 250, 25));

        var result = QuestFlow.ResultText(new QuestCompletionData
        {
            score = 90, rewardExp = 50, rewardCoins = 10, leveledUp = true, player = new PlayerStatsData { playerLevel = 2 },
        });
        Assert.Contains("คะแนน 90/100", result, StringComparison.Ordinal);
        Assert.Contains("Level 2", result, StringComparison.Ordinal);
        Assert.Contains("ไม่ได้รับซ้ำ", QuestFlow.ResultText(new QuestCompletionData { alreadyCompleted = true }), StringComparison.Ordinal);
    }
}
