using LanguageQuest.Client.Ai;

namespace LanguageQuest.Client.Tests;

public sealed class FreeTalkFlowTests
{
    private static NpcChatResponseData Reply(bool understood = true, string? quality = "best", bool ended = false) => new()
    {
        npcName = "Mia",
        nodeId = "size",
        dialogueCode = "DLG-CITY-001-ORDER",
        understood = understood,
        quality = quality,
        ended = ended,
        hintTh = "เลือกขนาด",
        suggestions = ["Small, please.", "Large, please."],
        remainingToday = 42,
    };

    [Fact]
    public void Requests_carry_the_node_and_the_trimmed_message()
    {
        var start = FreeTalkFlow.StartRequest();
        Assert.Equal(("", "", ""), (start.message, start.nodeId, start.dialogueCode));

        var answer = FreeTalkFlow.AnswerRequest(Reply(), "  small please  ");
        Assert.Equal(("small please", "size", "DLG-CITY-001-ORDER"), (answer.message, answer.nodeId, answer.dialogueCode));
        Assert.Equal("", FreeTalkFlow.AnswerRequest(null, "hi").nodeId);
    }

    [Theory]
    [InlineData(true, "best", "best", "ยอดเยี่ยม!")]
    [InlineData(true, "ok", "ok", "เข้าใจได้")]
    [InlineData(true, "poor", "poor", "เข้าใจ แต่ยังไม่ค่อยเหมาะ")]
    [InlineData(true, "", "ok", "เข้าใจ แต่ยังไม่ค่อยเหมาะ")] // JsonUtility reads null as ""
    [InlineData(false, "", "poor", "NPC ยังไม่เข้าใจ ลองพูดใหม่")]
    public void Feedback_follows_quality(bool understood, string quality, string colour, string title)
    {
        var r = Reply(understood, quality);
        Assert.Equal(colour, FreeTalkFlow.Quality(r));
        Assert.Equal(title, FreeTalkFlow.FeedbackTitle(r));
    }

    [Fact]
    public void Hint_lists_example_replies_and_prompt_shows_mode_and_quota()
    {
        Assert.Equal("เลือกขนาด\nลองพูด เช่น: \"Small, please.\"  /  \"Large, please.\"", FreeTalkFlow.HintText(Reply()));
        Assert.Null(FreeTalkFlow.HintText(new NpcChatResponseData()));

        var prompt = FreeTalkFlow.Prompt(Reply(), new AiStatusData { chatMode = "scripted", chatProvider = "offline" });
        Assert.Equal("พิมพ์ภาษาอังกฤษตอบ Mia แล้วกด Enter · โหมดออฟไลน์ (NPC ตอบตามบท) · วันนี้เหลือ 42 ข้อความ", prompt);
        Assert.Equal("โหมด AI (anthropic)", FreeTalkFlow.ModeText(new AiStatusData { chatMode = "ai", chatProvider = "anthropic" }));
    }

    [Fact]
    public void Voice_buttons_and_limits_come_from_the_status()
    {
        Assert.False(FreeTalkFlow.ShowMicButton(null));
        Assert.True(FreeTalkFlow.ShowMicButton(new AiStatusData { speechToTextAvailable = true }));
        Assert.True(FreeTalkFlow.ShowListenButton(new AiStatusData { textToSpeechAvailable = true }));
        Assert.Equal(200, FreeTalkFlow.MaxMessageLength(null));
        Assert.Equal(80, FreeTalkFlow.MaxMessageLength(new AiStatusData { maxMessageLength = 80 }));
    }

    [Theory]
    [InlineData(429, "ai_daily_limit", "วันนี้คุยอิสระครบโควตาแล้ว")]
    [InlineData(429, null, "ส่งข้อความเร็วเกินไป")]
    [InlineData(404, "npc_not_found", "ยังไม่มีบท")]
    [InlineData(0, null, "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้")]
    [InlineData(503, "dialogue_unavailable", "เซิร์ฟเวอร์ไม่พร้อมชั่วคราว")]
    [InlineData(500, null, "เซิร์ฟเวอร์มีปัญหา")]
    public void Errors_are_explained_in_thai(long status, string? code, string expected) =>
        Assert.Contains(expected, FreeTalkFlow.ErrorText(status, code), StringComparison.Ordinal);
}
