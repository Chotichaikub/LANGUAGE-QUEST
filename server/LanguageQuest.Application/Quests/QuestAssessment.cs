using System.Text.Json;

namespace LanguageQuest.Application.Quests;

/// <summary>
/// MVP2 M2.3 assessment of one quest try (MVP2 doc §6). Pure rules, unit tested:
/// - the quest score stays 100 − 10 × mistakes (QuestScoring), passing at the quest's pass score (70, checkpoints 75);
/// - dimension scores are the average of the graded steps' <b>first</b> tries (what the player could do without help);
/// - strengths and tips are short Thai texts per dimension; hard steps come back with their model answer.
/// Pronunciation is never scored from text.
/// </summary>
public static class QuestAssessment
{
    /// <summary>A step whose first try scored below this is listed for review with its model answer.</summary>
    public const int ReviewBelow = 70;

    public const int StrengthFrom = 85;

    public const int TipBelow = 70;

    /// <summary>Dialogue and vocabulary steps teach (always passed when finished); they are not graded.</summary>
    public static bool IsGraded(string stepType) => stepType is not ("Dialogue" or "Vocabulary");

    public static IReadOnlyDictionary<string, int> Dimensions(
        IReadOnlyList<(int StepOrder, string StepType)> steps,
        IReadOnlyList<(int StepOrder, string FirstDimensionsJson)> results)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(results);
        var graded = steps.Where(s => IsGraded(s.StepType)).Select(s => s.StepOrder).ToHashSet();
        var sums = new Dictionary<string, (int Total, int Count)>(StringComparer.Ordinal);
        foreach (var (order, json) in results)
        {
            if (!graded.Contains(order)) continue;
            Dictionary<string, int>? dims;
            try
            {
                dims = JsonSerializer.Deserialize<Dictionary<string, int>>(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            }
            catch (JsonException)
            {
                continue;
            }

            foreach (var (name, value) in dims ?? [])
            {
                var (total, count) = sums.GetValueOrDefault(name);
                sums[name] = (total + Math.Clamp(value, 0, 100), count + 1);
            }
        }

        return sums.OrderBy(d => Order(d.Key)).ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToDictionary(d => d.Key, d => (int)Math.Round((double)d.Value.Total / d.Value.Count, MidpointRounding.AwayFromZero), StringComparer.Ordinal);
    }

    public static IReadOnlyList<string> Strengths(IReadOnlyDictionary<string, int> dimensions) =>
        [.. (dimensions ?? new Dictionary<string, int>()).Where(d => d.Value >= StrengthFrom).Select(d => "จุดเด่น: " + NameTh(d.Key) + " (" + d.Value + ")")];

    public static IReadOnlyList<string> Tips(IReadOnlyDictionary<string, int> dimensions) =>
        [.. (dimensions ?? new Dictionary<string, int>()).Where(d => d.Value < TipBelow).OrderBy(d => d.Value).Select(d => TipTh(d.Key))];

    /// <summary>The answer to study for a graded step, or null when the step has none.</summary>
    public static string? ModelAnswer(string stepType, QuestStepContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return stepType switch
        {
            "Speaking" or "Writing" => content.SampleAnswer,
            "ArrangeSentence" => content.Sentence,
            "RolePlay" => content.Turns is { Count: > 0 } turns ? string.Join(" / ", turns.Select(t => t.SampleAnswer)) : null,
            "MultipleChoice" or "Listening" => content.Options?.FirstOrDefault(o => o.Id == content.CorrectOptionId)?.Text,
            "MatchVocabulary" => content.Pairs is { Count: > 0 } pairs ? string.Join(" · ", pairs.Select(p => p.Left + " = " + p.Right)) : null,
            _ => null,
        };
    }

    public static string NameTh(string dimension) => dimension switch
    {
        "taskCompletion" => "ทำภารกิจสำเร็จ",
        "meaning" => "สื่อความหมายตรงบริบท",
        "grammar" => "ไวยากรณ์",
        "vocabulary" => "คำศัพท์",
        "pragmatics" => "ความสุภาพและความเหมาะสม",
        "listening" => "การฟัง",
        "reading" => "การอ่าน",
        _ => dimension,
    };

    public static string TipTh(string dimension) => dimension switch
    {
        "taskCompletion" => "ควรฝึก: ตอบให้ครบทุกเรื่องที่โจทย์ถาม ลองอ่านเป้าหมายของเควสต์ก่อนตอบ",
        "meaning" => "ควรฝึก: ตอบให้ตรงกับสิ่งที่ถาม ฟัง/อ่านคำถามอีกครั้งก่อนตอบ",
        "grammar" => "ควรฝึก: ลำดับคำและรูปกริยา ลองทวนประโยคตัวอย่างแล้วเรียงตามโครงสร้าง",
        "vocabulary" => "ควรฝึก: คำศัพท์ของเควสต์นี้ กด R เพื่อทบทวนคำที่ถึงเวลา",
        "pragmatics" => "ควรฝึก: ความสุภาพ ใช้ please, Could you ...?, Excuse me ให้เหมาะกับคู่สนทนา",
        "listening" => "ควรฝึก: การฟังจับรายละเอียด เช่น เวลา ตัวเลข และสถานที่",
        "reading" => "ควรฝึก: การอ่านหาข้อมูลเฉพาะ อ่านคำถามก่อนแล้วค่อยหาคำตอบในข้อความ",
        _ => "ควรฝึก: " + dimension,
    };

    private static int Order(string dimension) => dimension switch
    {
        "taskCompletion" => 0,
        "meaning" => 1,
        "grammar" => 2,
        "vocabulary" => 3,
        "pragmatics" => 4,
        "listening" => 5,
        "reading" => 6,
        _ => 9,
    };
}
