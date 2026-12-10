using LanguageQuest.Client.Learning;

namespace LanguageQuest.Client.Tests;

public sealed class LearningFlowTests
{
    [Theory]
    [InlineData(0, "[--------------------]")]
    [InlineData(50, "[##########----------]")]
    [InlineData(67, "[#############-------]")]
    [InlineData(100, "[####################]")]
    [InlineData(150, "[####################]")]
    [InlineData(-5, "[--------------------]")]
    public void Ascii_bar(int score, string expected) => Assert.Equal(expected, LearningFlow.Bar(score));

    [Theory]
    [InlineData(0, "[<color=#5A6472>####################</color>]")]
    [InlineData(50, "[<color=#7CD992>##########</color><color=#5A6472>##########</color>]")]
    [InlineData(100, "[<color=#7CD992>####################</color>]")]
    public void Colored_bar_uses_one_glyph_in_two_colours(int score, string expected) =>
        Assert.Equal(expected, LearningFlow.ColoredBar(score));

    [Theory]
    [InlineData(0)]
    [InlineData(33)]
    [InlineData(67)]
    [InlineData(100)]
    public void Colored_bars_have_the_same_visible_width(int score)
    {
        var visible = System.Text.RegularExpressions.Regex.Replace(LearningFlow.ColoredBar(score), "<[^>]+>", "");
        Assert.Equal("[" + new string('#', LearningFlow.BarLength) + "]", visible);
    }

    [Fact]
    public void Skill_lines_show_thai_names_scores_and_missing_data()
    {
        Assert.Equal(LearningFlow.ColoredBar(67) + "   67  ไวยากรณ์และคำศัพท์  (3 ครั้ง)",
            LearningFlow.SkillLine(new SkillProgressData { skill = "GrammarVocabulary", score = 67, attempts = 3 }));
        Assert.Equal(LearningFlow.ColoredBar(100) + "  100  การฟัง  (1 ครั้ง)",
            LearningFlow.SkillLine(new SkillProgressData { skill = "Listening", score = 100, attempts = 1 }));
        Assert.Equal(LearningFlow.ColoredBar(0) + "    -    การเขียน  (ยังไม่มีข้อมูล)",
            LearningFlow.SkillLine(new SkillProgressData { skill = "Writing", score = 0, attempts = 0 }));
        Assert.Equal("ไวยากรณ์และคำศัพท์", LearningFlow.SkillNameTh("GrammarVocabulary")); // MVP1 servers
        Assert.Equal("ความเหมาะสมในการสื่อสาร", LearningFlow.SkillNameTh("Pragmatics")); // M2.3
        Assert.Equal("ความสุภาพ", LearningFlow.MistakeNameTh("Politeness"));
    }

    [Fact]
    public void Summary_lists_vocabulary_mistakes_and_recommendations()
    {
        var progress = new LearningProgressData
        {
            vocabulary = new VocabularySummaryData { learned = 5, mastered = 1, due = 3 },
            recentMistakes = [new MistakeSummaryData { mistakeType = "Politeness", count = 2 }, new MistakeSummaryData { mistakeType = "Grammar", count = 0 }],
        };
        var text = LearningFlow.SummaryText(progress,
        [
            new RecommendationData { kind = "Review", reasonTh = "มีคำศัพท์ที่ถึงเวลาทบทวน 3 คำ (กด R)" },
            new RecommendationData { kind = "Quest", questCode = "CITY-002", title = "Shopping", reasonTh = "ฝึกการพูด" },
        ]);

        Assert.Contains("เรียนแล้ว 5 · จำได้แม่น 1 · ถึงเวลาทบทวน 3", text, StringComparison.Ordinal);
        Assert.Contains("ข้อผิดพลาด 30 วันล่าสุด: ความสุภาพ 2", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ไวยากรณ์ 0", text, StringComparison.Ordinal);
        Assert.Contains("• Shopping (CITY-002) — ฝึกการพูด", text, StringComparison.Ordinal);
        Assert.Contains("ข้อผิดพลาด 30 วันล่าสุด: ไม่มี", LearningFlow.SummaryText(new LearningProgressData { recentMistakes = [] }, null), StringComparison.Ordinal);
    }

    [Fact]
    public void Times_are_shown_in_the_players_zone()
    {
        var bangkok = TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "ICT", "ICT");
        Assert.Equal("12/12 17:30", LearningFlow.LocalTime("2026-12-12T10:30:00Z", bangkok));
        Assert.Equal("12/12 17:30", LearningFlow.LocalTime("2026-12-12T10:30:00", bangkok)); // no offset = UTC
        Assert.Equal(string.Empty, LearningFlow.LocalTime("", bangkok));
        Assert.Equal(string.Empty, LearningFlow.LocalTime("nope", bangkok));
    }

    [Fact]
    public void Review_feedback_shows_meaning_example_and_next_review()
    {
        var text = LearningFlow.ReviewFeedback(new ReviewResultData
        {
            word = "to go", meaningTh = "ใส่แก้วกลับบ้าน", exampleSentence = "Is that for here or to go?", masteryScore = 25, nextReviewAt = "2026-12-12T10:30:00Z",
        });

        Assert.StartsWith("to go = ใส่แก้วกลับบ้าน\nตัวอย่าง: \"Is that for here or to go?\"\nความแม่นยำ 25% · ทบทวนอีกครั้ง ", text, StringComparison.Ordinal);
    }
}
