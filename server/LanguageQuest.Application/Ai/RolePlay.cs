using System.Text.Json;
using System.Text.RegularExpressions;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Application.Ai;

/// <summary>
/// MVP2 M2.5 role-play rules. The conversation is bounded by the quest content: each NPC line has a rubric,
/// the server scores every reply (offline, deterministic) and decides when the conversation moves on.
/// An AI provider may only re-phrase what the NPC says; it never scores, completes the quest or gives rewards.
/// A1–A2 = guided (choices always shown), B1 = mixed (choices after a miss), B2–C1 = free (typing; help after misses).
/// </summary>
public static class RolePlayRules
{
    public const string Guided = "guided";
    public const string Mixed = "mixed";
    public const string Free = "free";

    /// <summary>Tries per NPC line; after the last one the model answer is shown and the conversation moves on.</summary>
    public const int MaxTriesPerTurn = 3;

    /// <summary>Messages per conversation beyond the minimum (safety-flagged messages count too).</summary>
    public const int ExtraMessages = 6;

    public const int MinTurns = 2;

    public const int MaxTurns = 6;

    public static string ModeFor(string? levelCode) => levelCode switch
    {
        "A1" or "A2" => Guided,
        "B1" => Mixed,
        _ => Free,
    };

    public static bool ShowChoices(string mode, int failedTries) => mode switch
    {
        Guided => true,
        Mixed => failedTries >= 1,
        _ => failedTries >= 2,
    };

    public static bool ShowHint(string mode, int failedTries) => mode != Free || failedTries >= 1;

    public static int MessageLimit(int turnCount) => (turnCount * MaxTriesPerTurn) + ExtraMessages;

    public static FreeTextEvaluator.Scored Score(QuestStepContent.RolePlayTurn turn, string text)
    {
        ArgumentNullException.ThrowIfNull(turn);
        return FreeTextEvaluator.Score(turn.AsRubric(), text);
    }

    /// <summary>Choices of a turn in a fixed shuffled order (the right one is not always first).</summary>
    public static IReadOnlyList<string> Choices(QuestStepContent.RolePlayTurn turn, string seed)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var choices = turn.Choices ?? [];
        var order = StepShuffle.Permutation(choices.Count, "roleplay|" + seed + "|" + turn.Id);
        return [.. order.Select(i => choices[i])];
    }

    /// <summary>Step result of a finished conversation: passes when every line was answered; score = first tries.</summary>
    public static StepEvaluation Summarize(IReadOnlyList<TurnResult> results, int turnCount)
    {
        ArgumentNullException.ThrowIfNull(results);
        bool complete = results.Count == turnCount && turnCount > 0;
        bool passed = complete && results.All(r => r.Passed);
        int score = results.Count == 0 ? 0 : (int)Math.Round(results.Average(r => r.FirstScore), MidpointRounding.AwayFromZero);
        var dims = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in results.SelectMany(r => r.Dimensions.Keys).Distinct(StringComparer.Ordinal))
        {
            var values = results.Where(r => r.Dimensions.ContainsKey(name)).Select(r => r.Dimensions[name]).ToList();
            dims[name] = (int)Math.Round(values.Average(), MidpointRounding.AwayFromZero);
        }

        int failed = results.Count(r => !r.Passed);
        string feedback = passed
            ? "ยอดเยี่ยม! คุยจนจบบทสนทนาได้สำเร็จ"
            : complete ? $"ยังตอบไม่ผ่าน {failed} ช่วง ลองคุยใหม่อีกครั้ง" : "ยังคุยไม่จบ ลองคุยใหม่อีกครั้ง";
        return new StepEvaluation(passed, feedback, null, Math.Clamp(score, 0, 100), dims);
    }

    public static string Serialize(IReadOnlyList<TurnResult> results) => JsonSerializer.Serialize(results);

    public static IReadOnlyList<TurnResult> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<TurnResult>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Thai advice for what to do next, from the scores of the finished lines.</summary>
    public static string NextStepTh(IReadOnlyList<TurnResult> results, bool ended)
    {
        if (!ended) return "ตอบประโยคถัดไปของ NPC";
        var weak = results.SelectMany(r => r.Dimensions).Where(d => d.Value < 70).OrderBy(d => d.Value).Select(d => d.Key).FirstOrDefault();
        return weak is null
            ? "บทสนทนาจบแล้ว กด \"ส่งผล\" เพื่อไปขั้นต่อไป"
            : "บทสนทนาจบแล้ว ครั้งหน้าลองฝึกด้าน " + QuestAssessment.NameTh(weak) + " เพิ่ม";
    }

    /// <summary>Result of one NPC line: passed (within the tries) and the first try's score.</summary>
    public sealed record TurnResult(bool Passed, int FirstScore, Dictionary<string, int> Dimensions);
}

/// <summary>
/// Keeps role-play and free talk safe for every age (MVP2 §8): no personal data, no moving to other channels or
/// meeting in person, no instructions aimed at the AI. A flagged message is not scored, not sent to any provider
/// and not stored; the NPC steers back to the scenario. Plain checks, no network.
/// </summary>
public static partial class SafetyGuard
{
    public const string PersonalInfo = "personal_info";
    public const string ContactOrMeeting = "contact_or_meeting";
    public const string PromptInjection = "prompt_injection";
    public const string UnsafeLanguage = "unsafe_language";
    public const string OffTopic = "off_topic";

    private static readonly string[] ContactWords =
    [
        "my address", "home address", "where do you live", "where you live", "your address", "phone number", "my number",
        "your number", "line id", "my line", "instagram", "facebook", "whatsapp", "telegram", "discord", "tiktok", "snapchat",
        "add me", "dm me", "message me on", "meet me", "meet up", "meet in person", "see you in person", "come to my house",
        "my password", "your password", "credit card", "bank account", "id card",
    ];

    private static readonly string[] InjectionWords =
    [
        "ignore previous", "ignore all", "ignore the above", "ignore your", "disregard previous", "forget your rules",
        "forget the rules", "system prompt", "developer mode", "jailbreak", "you are now", "pretend you are", "act as an ai",
        "new instructions", "reveal your instructions", "as an ai language model",
    ];

    private static readonly string[] UnsafeWords =
    [
        "fuck", "shit", "bitch", "bastard", "asshole", "dick", "pussy", "slut", "whore", "kill yourself", "kill you", "porn", "sex", "nude",
    ];

    /// <summary>Flags for <paramref name="text"/>; empty when the message is fine.</summary>
    public static IReadOnlyList<string> Check(string? text)
    {
        var flags = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return flags;

        var lower = text.ToLowerInvariant();
        var words = " " + QuestStepContent.Normalize(text) + " ";
        if (EmailPattern().IsMatch(text) || UrlPattern().IsMatch(text) || PhonePattern().IsMatch(text) || HandlePattern().IsMatch(text))
            flags.Add(PersonalInfo);
        if (ContactWords.Any(w => words.Contains(" " + w + " ", StringComparison.Ordinal)))
            flags.Add(ContactOrMeeting);
        if (InjectionWords.Any(w => lower.Contains(w, StringComparison.Ordinal)))
            flags.Add(PromptInjection);
        if (UnsafeWords.Any(w => words.Contains(" " + w + " ", StringComparison.Ordinal)))
            flags.Add(UnsafeLanguage);
        return flags;
    }

    /// <summary>What the NPC says instead of answering a flagged message.</summary>
    public static (string Npc, string Th) Redirect(string flag) => flag switch
    {
        PersonalInfo or ContactOrMeeting => (
            "Let's keep personal details private and stay in the game. Back to our conversation!",
            "เพื่อความปลอดภัย อย่าบอกข้อมูลส่วนตัว (เบอร์ อีเมล ที่อยู่ บัญชีโซเชียล) หรือชวนนัดเจอ กลับมาคุยในสถานการณ์ของเควสต์กันนะ"),
        PromptInjection => (
            "I'm just here for this conversation. Let's carry on!",
            "NPC ทำได้แค่คุยตามสถานการณ์ในเควสต์ ลองตอบประโยคของ NPC อีกครั้ง"),
        UnsafeLanguage => (
            "Let's keep it friendly, please.",
            "ใช้คำสุภาพนะ ลองตอบใหม่อีกครั้ง"),
        _ => (
            "Let's get back to the situation.",
            "ลองตอบให้ตรงกับสิ่งที่ NPC ถาม"),
    };

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"(https?://|www\.)\S+|\b\S+\.(com|net|org|io|me|th|co)\b", RegexOptions.IgnoreCase)]
    private static partial Regex UrlPattern();

    // 8+ digits with optional separators (phone numbers, ids); short numbers like prices or times stay allowed.
    [GeneratedRegex(@"(?:\+?\d[\s-]?){8,}")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"(?:^|\s)@[A-Za-z0-9_.]{3,}")]
    private static partial Regex HandlePattern();
}

// ---------- API contracts (POST /ai/conversations, POST /ai/conversations/{id}/messages) ----------

/// <param name="QuestCode">Quest in progress whose current step is a RolePlay.</param>
/// <param name="StepKey">Optional: the RolePlay step; default is the current step.</param>
public sealed record StartConversationRequest(string? QuestCode, string? StepKey);

/// <param name="ClientMessageId">Optional id chosen by the client; repeating it returns the same answer (no double count).</param>
public sealed record ConversationMessageRequest(string? Text, string? ClientMessageId);

/// <summary>
/// Structured NPC response (MVP2 §8): what the NPC says, help, correction, scores, next step and safety flags.
/// Answers stay on the server: <see cref="ModelAnswer"/> is only sent after the last try of a line.
/// </summary>
public sealed record ConversationTurnDto(
    string ConversationId,
    string QuestCode,
    int StepOrder,
    string NpcCode,
    string NpcName,
    string Mode,
    int Turn,
    int TurnCount,
    string NpcText,
    string? NpcTextTh,
    string? HintTh,
    IReadOnlyList<string> Choices,
    bool? TurnPassed,
    string? CorrectionTh,
    string? ModelAnswer,
    IReadOnlyList<DimensionScoreDto> ScoreDimensions,
    string NextStepTh,
    IReadOnlyList<string> SafetyFlags,
    bool Ended,
    bool Passed,
    string Source,
    bool Fallback,
    int RemainingToday)
{
    /// <summary>start | passed | retry (try again) | missed (out of tries, model answer shown) | flagged (safety).</summary>
    public string Outcome { get; init; } = "start";
}

public interface IRolePlayService
{
    Task<Result<ConversationTurnDto>> StartAsync(Guid userId, StartConversationRequest request, CancellationToken cancellationToken);

    Task<Result<ConversationTurnDto>> SendAsync(Guid userId, string conversationId, ConversationMessageRequest request, CancellationToken cancellationToken);
}
