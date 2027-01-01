using LanguageQuest.Client.Quest;

namespace LanguageQuest.Client.Tests;

/// <summary>MVP2 M2.5: role-play screens in the dialogue box (choose or type, feedback, end).</summary>
public sealed class RolePlayFlowTests
{
    private static ConversationTurnData Turn(string outcome, string mode = "guided", string[]? choices = null) => new()
    {
        conversationId = "c", npcName = "Anna", mode = mode, turn = 2, turnCount = 3, npcText = "Hi", npcTextTh = "สวัสดี",
        choices = choices ?? [], outcome = outcome, safetyFlags = [],
    };

    [Fact]
    public void Choices_always_end_with_type_my_own()
    {
        Assert.Equal(["A", "B", RolePlayFlow.TypeOwn], RolePlayFlow.ChoiceTexts(Turn("start", choices: ["A", "", "B"])));
        Assert.Equal([RolePlayFlow.TypeOwn], RolePlayFlow.ChoiceTexts(null!));
        Assert.True(RolePlayFlow.TypeOnly(Turn("start", "free")));
        Assert.False(RolePlayFlow.TypeOnly(Turn("start", choices: ["A"])));
    }

    [Theory]
    [InlineData("guided", "เลือกคำตอบหรือพิมพ์เอง")]
    [InlineData("mixed", "พิมพ์เอง (มีตัวเลือกช่วยเมื่อตอบไม่ผ่าน)")]
    [InlineData("free", "พิมพ์โต้ตอบอิสระตามสถานการณ์")]
    public void Mode_is_explained_in_thai(string mode, string text) =>
        Assert.Equal("สวัสดี\n[" + text + "]", RolePlayFlow.HelpText(Turn("start", mode)));

    [Fact]
    public void Feedback_follows_the_outcome()
    {
        Assert.Equal("Anna  (ประโยค 2/3)", RolePlayFlow.Title("Anna", Turn("start")));
        Assert.False(RolePlayFlow.ShowFeedback(Turn("start")));
        Assert.False(RolePlayFlow.ShowFeedback(Turn("passed"))); // a clean pass goes straight on

        var retry = Turn("retry");
        retry.correctionTh = "ยังขาด: บอกที่มา (i'm from)";
        Assert.True(RolePlayFlow.ShowFeedback(retry));
        Assert.Equal(("poor", "ยังไม่ผ่าน ลองอีกครั้ง"), (RolePlayFlow.FeedbackQuality(retry), RolePlayFlow.FeedbackTitle(retry)));

        var missed = Turn("missed");
        missed.modelAnswer = "I'm from Thailand.";
        missed.safetyFlags = ["off_topic"];
        Assert.Equal("ตัวอย่างคำตอบ: I'm from Thailand.\nลองตอบให้ตรงกับสิ่งที่ NPC ถาม", RolePlayFlow.FeedbackText(missed));

        var flagged = Turn("flagged");
        flagged.correctionTh = "เพื่อความปลอดภัย อย่าบอกข้อมูลส่วนตัว";
        Assert.Equal(("ok", "เพื่อความปลอดภัย"), (RolePlayFlow.FeedbackQuality(flagged), RolePlayFlow.FeedbackTitle(flagged)));
    }

    [Fact]
    public void End_text_says_whether_every_line_passed()
    {
        var done = Turn("passed");
        done.ended = true;
        done.passed = true;
        done.nextStepTh = "ส่งผล";
        Assert.Equal("คุยจบแล้ว ผ่านทุกประโยค!\nส่งผล", RolePlayFlow.EndText(done));
        done.passed = false;
        done.nextStepTh = "";
        Assert.StartsWith("คุยจบแล้ว แต่ยังมีประโยคที่ไม่ผ่าน", RolePlayFlow.EndText(done), StringComparison.Ordinal);
    }

    [Fact]
    public void Role_play_steps_are_supported_when_they_have_turns()
    {
        Assert.True(QuestFlow.IsSupported(new QuestStepData { stepType = QuestFlow.RolePlay, turnCount = 3 }));
        Assert.False(QuestFlow.IsSupported(new QuestStepData { stepType = QuestFlow.RolePlay }));
    }
}

/// <summary>MVP2 M2.7: account deletion texts in the settings screen.</summary>
public sealed class DeleteAccountSettingsTests
{
    [Fact]
    public void The_delete_option_appears_only_when_signed_in()
    {
        var settings = new LanguageQuest.Client.Settings.GameSettings();
        Assert.Equal(2, settings.MenuChoices(false).Length);
        var signedIn = settings.MenuChoices(true);
        Assert.Equal(3, signedIn.Length);
        Assert.Equal(LanguageQuest.Client.Settings.GameSettings.DeleteAccountChoice, signedIn[2]);
    }

    [Theory]
    [InlineData(204, "ลบบัญชีและข้อมูลทั้งหมดแล้ว")]
    [InlineData(401, "รหัสผ่านไม่ถูกต้อง หรือหมดเวลาเข้าสู่ระบบ ยังไม่ได้ลบอะไร")]
    [InlineData(0, "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้ ยังไม่ได้ลบอะไร")]
    [InlineData(500, "ลบไม่สำเร็จ (500) ยังไม่ได้ลบอะไร")]
    public void Delete_results_are_explained_in_thai(long status, string text) =>
        Assert.Equal(text, LanguageQuest.Client.Settings.GameSettings.DeleteResultTh(status));
}
