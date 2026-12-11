using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Quests;

namespace LanguageQuest.Infrastructure.Tests;

/// <summary>MVP2 M2.3: assessment rules (dimensions from first tries, strengths/tips, model answers, skills, fail/retry).</summary>
public sealed class QuestAssessmentTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Dimensions_average_the_first_tries_of_graded_steps_only()
    {
        var steps = new List<(int, string)> { (1, "Dialogue"), (2, "Vocabulary"), (3, "MultipleChoice"), (4, "Speaking") };
        var results = new List<(int, string)>
        {
            (1, """{"taskCompletion":100}"""),          // teaching step: ignored
            (2, """{"taskCompletion":100}"""),
            (3, """{"taskCompletion":0,"reading":0}"""),
            (4, """{"taskCompletion":100,"meaning":100,"pragmatics":50}"""),
        };

        var dims = QuestAssessment.Dimensions(steps, results);

        Assert.Equal(["taskCompletion", "meaning", "pragmatics", "reading"], dims.Keys);
        Assert.Equal((50, 100, 50, 0), (dims["taskCompletion"], dims["meaning"], dims["pragmatics"], dims["reading"]));
    }

    [Fact]
    public void Broken_dimension_json_is_skipped()
    {
        var dims = QuestAssessment.Dimensions([(1, "Speaking"), (2, "Writing")], [(1, "not json"), (2, """{"grammar":80}""")]);

        Assert.Equal(80, Assert.Single(dims).Value);
    }

    [Fact]
    public void Strengths_and_tips_are_thai_and_ordered_weakest_first()
    {
        var dims = new Dictionary<string, int> { ["meaning"] = 100, ["grammar"] = 40, ["pragmatics"] = 60, ["vocabulary"] = 75 };

        Assert.Equal(["จุดเด่น: สื่อความหมายตรงบริบท (100)"], QuestAssessment.Strengths(dims));
        var tips = QuestAssessment.Tips(dims);
        Assert.Equal(2, tips.Count);
        Assert.Contains("ลำดับคำ", tips[0], StringComparison.Ordinal);     // grammar 40 first
        Assert.Contains("please", tips[1], StringComparison.Ordinal);     // pragmatics 60
    }

    [Fact]
    public void Model_answers_come_from_the_step_content()
    {
        var mc = QuestStepContent.Parse("""{"question":"Q","options":[{"id":"a","text":"No"},{"id":"b","text":"Yes, please."}],"correctOptionId":"b"}""")!;
        var arrange = QuestStepContent.Parse("""{"sentence":"I like tea."}""")!;

        Assert.Equal("Yes, please.", QuestAssessment.ModelAnswer("MultipleChoice", mc));
        Assert.Equal("I like tea.", QuestAssessment.ModelAnswer("ArrangeSentence", arrange));
        Assert.Null(QuestAssessment.ModelAnswer("Dialogue", arrange));
        Assert.False(QuestAssessment.IsGraded("Vocabulary"));
        Assert.True(QuestAssessment.IsGraded("MatchVocabulary"));
    }

    [Fact]
    public void Steps_measure_skills_from_their_type_and_rubric()
    {
        var speaking = LearningRules.Measure("Speaking", 67, new Dictionary<string, int> { ["taskCompletion"] = 67, ["pragmatics"] = 0, ["grammar"] = 100 }, null);
        Assert.Equal(new Dictionary<SkillType, int> { [SkillType.Speaking] = 67, [SkillType.Pragmatics] = 0, [SkillType.Grammar] = 100 }, speaking);

        var polite = LearningRules.Measure("MultipleChoice", 100, new Dictionary<string, int> { ["reading"] = 100 }, "Politeness");
        Assert.Equal(new Dictionary<SkillType, int> { [SkillType.Reading] = 100, [SkillType.Pragmatics] = 100 }, polite);

        Assert.Equal([SkillType.Grammar, SkillType.Reading], LearningRules.SkillsFor("ArrangeSentence"));
        Assert.Equal("ความเหมาะสมในการสื่อสาร", LearningRules.SkillNameTh(SkillType.Pragmatics));
    }

    [Fact]
    public void A_failed_quest_can_be_restarted_from_step_one()
    {
        var progress = PlayerQuest.Start(Guid.NewGuid(), 5, Now);
        progress.RecordAttempt(1, passed: true);
        progress.RecordAttempt(2, passed: false);

        Assert.Throws<InvalidOperationException>(() => progress.Restart(Now)); // only failed quests restart
        progress.Fail(60, Now);
        Assert.Equal((QuestStatus.Failed, 60), (progress.Status, progress.Score));
        Assert.Throws<InvalidOperationException>(() => progress.Complete(60, Now));

        progress.Restart(Now.AddMinutes(5));
        Assert.Equal((QuestStatus.InProgress, 1, 0, (int?)null), (progress.Status, progress.CurrentStepOrder, progress.MistakeCount, progress.Score));
    }

    [Fact]
    public void Step_results_keep_the_first_try_and_the_best_try()
    {
        var step = PlayerQuestStep.Start(1, 3);
        step.RecordAttempt(false, 40, """{"grammar":40}""", Now);
        step.RecordAttempt(true, 100, """{"grammar":100}""", Now);

        Assert.Equal((40, """{"grammar":40}""", 100, 2), (step.FirstScore, step.FirstDimensionsJson, step.BestScore, step.Attempts));
    }

    [Fact]
    public void Attempts_pass_at_the_pass_score()
    {
        Assert.True(QuestAttempt.Record(1, Guid.NewGuid(), 5, 1, Now, Now, 70, 70, 3, "{}", 1).Passed);
        Assert.False(QuestAttempt.Record(1, Guid.NewGuid(), 26, 1, Now, Now, 70, 75, 3, "{}", 1).Passed); // checkpoint
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestAttempt.Record(1, Guid.NewGuid(), 5, 0, Now, Now, 70, 70, 3, "{}", 1));
    }
}
