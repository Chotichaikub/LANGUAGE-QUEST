using LanguageQuest.Client.Achievements;
using LanguageQuest.Client.Learning;
using LanguageQuest.Client.Settings;

namespace LanguageQuest.Client.Tests;

public sealed class AchievementFlowTests
{
    private static AchievementEarnedData Earned(string nameTh, int exp) => new() { code = "X", name = "X", nameTh = nameTh, rewardExp = exp };

    [Fact]
    public void Earned_text_lists_names_and_exp_or_is_null()
    {
        Assert.Null(AchievementFlow.EarnedText(null));
        Assert.Null(AchievementFlow.EarnedText([]));
        Assert.Equal("ปลดล็อกความสำเร็จ: เควสต์แรก (+20 EXP) · เลเวลอัป",
            AchievementFlow.EarnedText([Earned("เควสต์แรก", 20), Earned("เลเวลอัป", 0)]));
        Assert.Equal("ปลดล็อกความสำเร็จ: First", AchievementFlow.EarnedText([new AchievementEarnedData { name = "First", nameTh = "" }]));
    }

    [Fact]
    public void List_shows_done_or_progress()
    {
        var items = new[]
        {
            new AchievementData { nameTh = "เควสต์แรก", descriptionTh = "ทำเควสต์ 1 เควสต์", rewardExp = 20, earned = true, current = 1, target = 1 },
            new AchievementData { nameTh = "ขยันทบทวน", descriptionTh = "ทบทวน 10 ครั้ง", rewardExp = 20, current = 2, target = 10 },
        };
        Assert.Equal("[สำเร็จ] เควสต์แรก (+20 EXP) — ทำเควสต์ 1 เควสต์\n[2/10] ขยันทบทวน (+20 EXP) — ทบทวน 10 ครั้ง", AchievementFlow.ListText(items));
        Assert.Equal(1, AchievementFlow.EarnedCount(items));
        Assert.Equal("ยังไม่มีความสำเร็จ", AchievementFlow.ListText(null));
    }

    [Fact]
    public void Dashboard_text_has_level_counts_and_achievements()
    {
        var text = AchievementFlow.DashboardText(new DashboardData
        {
            player = new DashboardPlayerData { playerLevel = 2, totalExp = 130, coins = 10, expForNextLevel = 250 },
            questsCompleted = 1, questsAvailable = 2, wordsLearned = 5, wordsMastered = 0, reviewsAnswered = 10, freeTalksCompleted = 1,
            achievementsEarned = 5, achievementsTotal = 6,
        });
        Assert.Equal("Lv 2 · EXP 130/250 · Coins 10 · ความสำเร็จ 5/6\nเควสต์สำเร็จ 1/2 · คำศัพท์ 5 (แม่น 0) · ทบทวน 10 ครั้ง · คุยอิสระจบ 1 ครั้ง", text);
        Assert.Null(AchievementFlow.DashboardText(null));
    }

    [Fact]
    public void Review_feedback_mentions_new_achievements()
    {
        var text = LearningFlow.ReviewFeedback(new ReviewResultData
        {
            word = "latte", meaningTh = "ลาเต้", masteryScore = 25, nextReviewAt = "2026-12-12T10:00:00Z",
            newAchievements = [Earned("ขยันทบทวน", 20)],
        });
        Assert.EndsWith("\nปลดล็อกความสำเร็จ: ขยันทบทวน (+20 EXP)", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TextSize.Small, TextSize.Medium, 0.85f, "เล็ก")]
    [InlineData(TextSize.Medium, TextSize.Large, 1f, "กลาง")]
    [InlineData(TextSize.Large, TextSize.ExtraLarge, 1.2f, "ใหญ่")]
    [InlineData(TextSize.ExtraLarge, TextSize.Small, 1.4f, "ใหญ่มาก")]
    public void Text_sizes_cycle_with_scale_and_thai_name(TextSize size, TextSize next, float scale, string name)
    {
        Assert.Equal(next, GameSettings.Next(size));
        Assert.Equal(scale, GameSettings.Scale(size), 3);
        Assert.Equal(name, GameSettings.NameTh(size));
    }

    [Fact]
    public void Stored_settings_are_read_safely_and_shown_in_the_menu()
    {
        Assert.Equal(TextSize.Medium, GameSettings.FromStored(99));
        Assert.Equal(TextSize.Large, GameSettings.FromStored(2));
        var menu = new GameSettings { TextSize = TextSize.Large, ShowTranslationByDefault = false }.MenuChoices();
        Assert.Equal(["ขนาดตัวอักษร: ใหญ่  (กดเพื่อเปลี่ยน)", "คำแปลไทยตอนเริ่มบทสนทนา: ปิด  (กดเพื่อเปลี่ยน)"], menu);
    }
}
