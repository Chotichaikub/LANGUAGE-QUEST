using LanguageQuest.Client.Quest;

namespace LanguageQuest.Client.Tests;

/// <summary>MVP2 M2.1 client logic: Quest Board texts/decisions and the Match/Arrange step sessions.</summary>
public sealed class QuestBoardAndSessionTests
{
    private static QuestStepData MatchStep() => new()
    {
        stepType = QuestFlow.MatchVocabulary,
        matchLeft = [new() { id = "p1", text = "hello" }, new() { id = "p2", text = "goodbye" }, new() { id = "p3", text = "thanks" }],
        matchRight = [new() { id = "r1", text = "ขอบคุณ" }, new() { id = "r2", text = "สวัสดี" }, new() { id = "r3", text = "ลาก่อน" }],
    };

    private static QuestStepData ArrangeStep() => new()
    {
        stepType = QuestFlow.ArrangeSentence,
        tiles = [new() { id = "t1", text = "name" }, new() { id = "t2", text = "My" }, new() { id = "t3", text = "is" }, new() { id = "t4", text = "Sam." }],
    };

    [Fact]
    public void Match_session_pairs_the_current_item_and_can_undo()
    {
        var match = new MatchSession(MatchStep());
        Assert.Equal("hello", match.Current.text);
        Assert.Equal(["ขอบคุณ", "สวัสดี", "ลาก่อน"], match.ChoiceTexts()); // no undo yet

        Assert.True(match.Choose(1));                                 // hello = สวัสดี
        Assert.Equal("goodbye", match.Current.text);
        Assert.Equal("hello  =  สวัสดี", match.SummaryText());
        Assert.Equal(["ขอบคุณ", "ลาก่อน", ArrangeSession.UndoLabel], match.ChoiceTexts());

        Assert.True(match.Choose(2));                                 // undo
        Assert.Equal("hello", match.Current.text);
        Assert.Equal(3, match.ChoiceTexts().Length);

        match.Choose(Array.IndexOf(match.ChoiceTexts(), "สวัสดี"));
        match.Choose(Array.IndexOf(match.ChoiceTexts(), "ลาก่อน"));
        Assert.False(match.Choose(9));                                // out of range: ignored
        match.Choose(Array.IndexOf(match.ChoiceTexts(), "ขอบคุณ"));

        Assert.True(match.IsComplete);
        Assert.Null(match.Current);
        Assert.Equal(["p1:r2", "p2:r3", "p3:r1"], match.Answer());
    }

    [Fact]
    public void Arrange_session_builds_the_sentence_and_undo_returns_the_tile()
    {
        var arrange = new ArrangeSession(ArrangeStep());
        Assert.Equal(["name", "My", "is", "Sam."], arrange.ChoiceTexts());

        arrange.Choose(1);                                            // My
        arrange.Choose(1);                                            // is (list shrank)
        Assert.Equal("My is", arrange.Sentence());
        Assert.Equal(["name", "Sam.", ArrangeSession.UndoLabel], arrange.ChoiceTexts());

        arrange.Choose(2);                                            // undo "is"
        Assert.Equal("My", arrange.Sentence());
        arrange.Choose(0);                                            // name
        arrange.Choose(Array.IndexOf(arrange.ChoiceTexts(), "is"));
        arrange.Choose(Array.IndexOf(arrange.ChoiceTexts(), "Sam."));

        Assert.True(arrange.IsComplete);
        Assert.Equal("My name is Sam.", arrange.Sentence());
        Assert.Equal(["t2", "t1", "t3", "t4"], arrange.Answer());
        Assert.False(new ArrangeSession(new QuestStepData()).IsComplete); // no tiles: never "complete"
    }

    [Fact]
    public void New_step_types_are_supported_only_with_their_data()
    {
        Assert.True(QuestFlow.IsSupported(MatchStep()));
        Assert.True(QuestFlow.IsSupported(ArrangeStep()));
        Assert.False(QuestFlow.IsSupported(new QuestStepData { stepType = QuestFlow.MatchVocabulary, matchLeft = [new() { id = "p1" }], matchRight = [] }));
        Assert.False(QuestFlow.IsSupported(new QuestStepData { stepType = QuestFlow.Listening, transcript = "" }));
        Assert.True(QuestFlow.IsSupported(new QuestStepData { stepType = QuestFlow.Listening, transcript = "I wake up at seven." }));
        Assert.False(QuestFlow.IsSupported(new QuestStepData { stepType = "RolePlay" }));
        Assert.True(QuestFlow.IsLearningStep(new QuestStepData { stepType = QuestFlow.Vocabulary }));
        Assert.False(QuestFlow.IsLearningStep(MatchStep()));
    }

    [Fact]
    public void Score_text_lists_dimensions_in_thai()
    {
        var result = new StepResultData
        {
            score = 67,
            dimensions = [new() { name = "taskCompletion", score = 67 }, new() { name = "meaning", score = 67 }, new() { name = "pragmatics", score = 0 }],
        };

        Assert.Equal("คะแนน 67 · ทำภารกิจ 67 · ความหมาย 67 · ความสุภาพ/เหมาะสม 0", QuestFlow.ScoreText(result));
        Assert.Null(QuestFlow.ScoreText(new StepResultData()));
        Assert.Equal("การฟัง", QuestFlow.DimensionName("listening")); // every name the server sends has a Thai label
        Assert.Equal("การอ่าน", QuestFlow.DimensionName("reading"));
    }

    [Theory]
    [InlineData("Available", true, "[พร้อม]")]
    [InlineData("InProgress", true, "[กำลังทำ]")]
    [InlineData("Completed", true, "[ผ่านแล้ว]")]
    [InlineData("Locked", true, "[ล็อก]")]
    [InlineData("Available", false, "[เร็วๆ นี้]")]
    [InlineData("Locked", false, "[เร็วๆ นี้]")]
    [InlineData("Failed", true, "[ลองใหม่]")]
    public void Board_status_labels(string status, bool playable, string expected) =>
        Assert.Equal(expected, QuestBoardFlow.StatusLabel(new QuestPathItemData { status = status, playable = playable }));

    [Fact]
    public void Board_pages_hold_six_quests()
    {
        var items = Enumerable.Range(1, 14).Select(i => new QuestPathItemData { questCode = "Q" + i }).ToArray();

        Assert.Equal(3, QuestBoardFlow.PageCount(items));
        Assert.Equal(["Q7", "Q8", "Q9", "Q10", "Q11", "Q12"], QuestBoardFlow.Page(items, 1).Select(q => q.questCode));
        Assert.Equal(["Q13", "Q14"], QuestBoardFlow.Page(items, 2).Select(q => q.questCode));
        Assert.Empty(QuestBoardFlow.Page(items, 3));
        Assert.Equal(1, QuestBoardFlow.PageCount([]));
    }

    [Fact]
    public void Board_detail_explains_what_the_player_can_do()
    {
        var step = new QuestStepData { stepOrder = 1, stepType = QuestFlow.Vocabulary };
        var quest = new QuestDetailData
        {
            title = "Hello",
            levelCode = "A1",
            status = "Locked",
            rewardExp = 50,
            rewardCoins = 10,
            estimatedMinutes = 5,
            passScore = 70,
            steps = [step],
            objectives = ["Greet someone"],
            skills = ["Speaking"],
            scenario = new QuestScenarioData { context = "New neighbor.", npcRole = "Friend" },
            missingPrerequisites = ["A1-HOME-001"],
        };

        Assert.Equal(BoardAction.Locked, QuestBoardFlow.Action(quest));
        Assert.False(QuestBoardFlow.CanPlay(quest));
        Assert.Equal([QuestBoardFlow.Back], QuestBoardFlow.DetailChoices(quest));
        var text = QuestBoardFlow.DetailText(quest);
        Assert.Contains("สถานการณ์: New neighbor. (คู่สนทนา: Friend)", text, StringComparison.Ordinal);
        Assert.Contains("  • Greet someone", text, StringComparison.Ordinal);
        Assert.Contains("ระดับ A1 · ประมาณ 5 นาที · 1 ขั้น · ผ่านที่ 70 คะแนน", text, StringComparison.Ordinal);
        Assert.Contains("ล็อกอยู่: ต้องผ่าน A1-HOME-001 ก่อน", text, StringComparison.Ordinal);

        quest.status = "Available";
        Assert.True(QuestBoardFlow.CanPlay(quest));
        Assert.Equal(["เริ่มเควสต์", QuestBoardFlow.Back], QuestBoardFlow.DetailChoices(quest));

        quest.status = "Completed";
        Assert.Equal(BoardAction.Completed, QuestBoardFlow.Action(quest));
        Assert.False(QuestBoardFlow.CanPlay(quest));

        quest.steps = [];
        quest.status = "Available";
        Assert.Equal(BoardAction.ComingSoon, QuestBoardFlow.Action(quest));
        Assert.Contains("เร็วๆ นี้", QuestBoardFlow.DetailText(quest), StringComparison.Ordinal);
    }

    [Fact]
    public void Failed_results_explain_the_pass_score_and_offer_a_retry()
    {
        var failed = new QuestCompletionData
        {
            status = "Failed", passed = false, score = 60, passScore = 70, attemptNumber = 1,
            dimensions = [new() { name = "taskCompletion", score = 100 }, new() { name = "reading", score = 0 }],
            tipsTh = ["ควรฝึก: การอ่าน"],
            review = [new() { stepOrder = 3, instruction = "Choose the most polite way to order.", modelAnswer = "Can I have a small latte, please?" }],
        };

        Assert.True(QuestFlow.IsFailed(failed));
        var text = QuestFlow.ResultText(failed);
        Assert.StartsWith("คะแนน 60/100 · ต้องได้อย่างน้อย 70 จึงจะผ่าน (ครั้งที่ 1)", text, StringComparison.Ordinal);
        Assert.Contains("ทำภารกิจ 100 · การอ่าน 0", text, StringComparison.Ordinal);
        Assert.Contains("ควรฝึก: การอ่าน", text, StringComparison.Ordinal);
        Assert.DoesNotContain("EXP", text, StringComparison.Ordinal);
        Assert.Equal("• ขั้นที่ 3: Choose the most polite way to order.\n   → Can I have a small latte, please?", QuestFlow.ReviewText(failed));

        var quest = new QuestDetailData { status = "Failed", passScore = 70, steps = [new QuestStepData { stepOrder = 1, stepType = QuestFlow.Vocabulary }] };
        Assert.Equal(BoardAction.Retry, QuestBoardFlow.Action(quest));
        Assert.True(QuestBoardFlow.CanPlay(quest));
        Assert.Equal(["เริ่มใหม่อีกครั้ง", QuestBoardFlow.Back], QuestBoardFlow.DetailChoices(quest));
        Assert.Contains("ต้องได้ 70 คะแนน", QuestBoardFlow.DetailText(quest), StringComparison.Ordinal);
        Assert.Equal(QuestEntry.Offer, QuestFlow.Entry(quest));
    }

    [Fact]
    public void Passed_checkpoints_say_the_next_level_is_open()
    {
        var passed = new QuestCompletionData { status = "Completed", passed = true, score = 90, passScore = 75, isCheckpoint = true, rewardExp = 50, rewardCoins = 10 };

        Assert.False(QuestFlow.IsFailed(passed));
        Assert.Contains("ผ่านด่านทดสอบ! ปลดล็อกระดับถัดไปแล้ว", QuestFlow.ResultText(passed), StringComparison.Ordinal);
        Assert.Equal(string.Empty, QuestFlow.ReviewText(passed));
    }
}
