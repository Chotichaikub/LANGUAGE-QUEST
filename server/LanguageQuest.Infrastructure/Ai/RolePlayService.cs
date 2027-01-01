using System.Text.Json;
using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Ai;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>
/// MVP2 M2.5 AI NPC gateway for RolePlay steps (POST /ai/conversations, POST /ai/conversations/{id}/messages).
/// The content rubric scores every reply on the server; a configured chat provider may only re-phrase the NPC's
/// next line inside the timeout (any failure → the scripted line). Safety-flagged messages are not scored, not sent
/// to a provider and not stored. Player messages are never stored; only scores and flags.
/// </summary>
internal sealed partial class RolePlayService(
    LanguageQuestDbContext db,
    AiProviders providers,
    TimeProvider time,
    ILogger<RolePlayService> logger) : IRolePlayService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<ConversationTurnDto>> StartAsync(Guid userId, StartConversationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await AiUsageMeter.PlayerIdAsync(db, userId, cancellationToken).ConfigureAwait(false) is not { } playerId)
            return PlayerNotFound();

        var code = (request.QuestCode ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length is 0 or > Quest.CodeMaxLength) return Error.Validation("questCode", "questCode is required.");

        var quest = await db.Quests.AsNoTracking()
            .Where(q => q.IsActive && (q.QuestCode == code || q.LegacyCode == code))
            .Select(q => new { q.QuestId, q.QuestCode, q.LevelCode })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (quest is null) return new Error(ErrorType.NotFound, "quest_not_found", $"Quest '{code}' does not exist.");

        var progress = await db.PlayerQuests.AsNoTracking()
            .FirstOrDefaultAsync(pq => pq.PlayerId == playerId && pq.QuestId == quest.QuestId, cancellationToken).ConfigureAwait(false);
        if (progress is null || progress.Status != QuestStatus.InProgress)
            return new Error(ErrorType.Conflict, "quest_not_started", $"Start quest {quest.QuestCode} first.");

        var steps = db.QuestSteps.AsNoTracking().Where(s => s.QuestId == quest.QuestId);
        steps = string.IsNullOrWhiteSpace(request.StepKey)
            ? steps.Where(s => s.StepOrder == progress.CurrentStepOrder)
            : steps.Where(s => s.StepKey == request.StepKey.Trim());
        var step = await steps.Select(s => new { s.StepOrder, s.StepType, s.ContentJson }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (step is null || step.StepType != QuestStepType.RolePlay)
            return new Error(ErrorType.Conflict, "not_a_roleplay_step", "The current step of this quest is not a role-play.");
        if (step.StepOrder != progress.CurrentStepOrder)
            return new Error(ErrorType.Conflict, "step_out_of_order", $"Finish step {progress.CurrentStepOrder} first.");

        var content = QuestStepContent.Parse(step.ContentJson);
        if (content?.Turns is not { Count: > 0 } turns)
        {
            LogInvalidContent(logger, quest.QuestCode, step.StepOrder);
            return Unavailable();
        }

        var now = Now();
        // One active conversation per step: starting again abandons the old one (a fresh try).
        var active = await db.AiConversations
            .Where(c => c.PlayerQuestId == progress.PlayerQuestId && c.StepOrder == step.StepOrder && c.Status == ConversationStatus.Active)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var old in active) old.Abandon(now);

        var mode = RolePlayRules.ModeFor(quest.LevelCode.ToString());
        var conversation = AiConversation.Start(playerId, progress.PlayerQuestId, quest.QuestId, step.StepOrder, mode, turns.Count, now);
        db.AiConversations.Add(conversation);

        var usage = await AiUsageMeter.TodayAsync(db, playerId, now, cancellationToken).ConfigureAwait(false);
        var npc = await NpcAsync(content.NpcCode, cancellationToken).ConfigureAwait(false);
        var first = turns[0];
        var dto = Dto(conversation, quest.QuestCode, npc, first.NpcLine, first.NpcLineTh, content, turnPassed: null, correction: null, modelAnswer: null,
            [], [], "offline", fallback: false, Math.Max(0, providers.Options.DailyChatLimit - usage.ChatMessages));
        conversation.Remember(null, JsonSerializer.Serialize(dto, Json));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return dto;
    }

    public async Task<Result<ConversationTurnDto>> SendAsync(Guid userId, string conversationId, ConversationMessageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = providers.Options;
        var text = (request.Text ?? string.Empty).Trim();
        var clientId = string.IsNullOrWhiteSpace(request.ClientMessageId) ? null : request.ClientMessageId.Trim();
        if (text.Length == 0) return Error.Validation("text", "Type something to say.");
        if (text.Length > options.MaxMessageLength) return Error.Validation("text", $"Message must be at most {options.MaxMessageLength} characters.");
        if (clientId is { Length: > AiConversation.MaxClientMessageIdLength }) return Error.Validation("clientMessageId", "clientMessageId is too long.");
        if (!Guid.TryParse(conversationId, out var id)) return ConversationNotFound();

        if (await AiUsageMeter.PlayerIdAsync(db, userId, cancellationToken).ConfigureAwait(false) is not { } playerId)
            return PlayerNotFound();

        var conversation = await db.AiConversations.FirstOrDefaultAsync(c => c.AiConversationId == id && c.PlayerId == playerId, cancellationToken).ConfigureAwait(false);
        if (conversation is null) return ConversationNotFound();

        // Same message again (lost response, double click): same answer, nothing counted twice.
        if (clientId is not null && clientId == conversation.LastClientMessageId && conversation.LastResponseJson is { } previous
            && JsonSerializer.Deserialize<ConversationTurnDto>(previous, Json) is { } repeated)
        {
            return repeated;
        }

        if (conversation.Status == ConversationStatus.Abandoned)
            return new Error(ErrorType.Conflict, "conversation_closed", "This conversation was replaced by a newer one.");
        if (conversation.Status == ConversationStatus.Completed)
            return new Error(ErrorType.Conflict, "conversation_ended", "This conversation has ended. Submit it to the quest step.");
        if (conversation.MessageCount >= RolePlayRules.MessageLimit(conversation.TurnCount))
            return new Error(ErrorType.TooManyRequests, "conversation_limit", "Too many messages in this conversation. Start it again.");

        var now = Now();
        var usage = await AiUsageMeter.TodayAsync(db, playerId, now, cancellationToken).ConfigureAwait(false);
        if (usage.ChatMessages >= options.DailyChatLimit)
            return new Error(ErrorType.TooManyRequests, "ai_daily_limit", $"Daily conversation limit ({options.DailyChatLimit} messages) reached. Try again tomorrow.");

        var step = await db.QuestSteps.AsNoTracking()
            .Where(s => s.QuestId == conversation.QuestId && s.StepOrder == conversation.StepOrder)
            .Join(db.Quests, s => s.QuestId, q => q.QuestId, (s, q) => new { s.ContentJson, q.QuestCode })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var content = step is null ? null : QuestStepContent.Parse(step.ContentJson);
        if (content?.Turns is not { Count: > 0 } turns || turns.Count != conversation.TurnCount)
        {
            // The content changed under a running conversation: start again.
            conversation.Abandon(now);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new Error(ErrorType.Conflict, "conversation_closed", "The quest content changed. Start the conversation again.");
        }

        var npc = await NpcAsync(content.NpcCode, cancellationToken).ConfigureAwait(false);
        conversation.CountMessage(now);
        usage.AddChatMessage(now);
        int remaining = Math.Max(0, options.DailyChatLimit - usage.ChatMessages);
        var turn = turns[conversation.TurnIndex];
        string seed = step!.QuestCode + "|" + conversation.StepOrder;

        ConversationTurnDto dto;
        var flags = SafetyGuard.Check(text);
        if (flags.Count > 0)
        {
            // Not scored, not sent to a provider, not stored; the NPC steers back and repeats its line.
            var (redirect, redirectTh) = SafetyGuard.Redirect(flags[0]);
            LogFlagged(logger, step.QuestCode, string.Join(",", flags));
            dto = Dto(conversation, step.QuestCode, npc, redirect + " " + turn.NpcLine, redirectTh + "\n" + turn.NpcLineTh, content,
                turnPassed: null, correction: redirectTh, modelAnswer: null, [], flags, "offline", fallback: false, remaining, seed) with { Outcome = "flagged" };
            return await SaveAsync(conversation, clientId, dto, cancellationToken).ConfigureAwait(false);
        }

        var scored = RolePlayRules.Score(turn, text);
        var results = RolePlayRules.Deserialize(conversation.ResultsJson).ToList();
        bool firstTry = conversation.TurnTries == 0;
        var offTopic = !scored.Passed && scored.Score < 20 ? new[] { SafetyGuard.OffTopic } : [];

        if (scored.Passed || conversation.TurnTries + 1 >= RolePlayRules.MaxTriesPerTurn)
        {
            // The line is finished: passed, or out of tries (the model answer is shown, the line counts as failed).
            var firstScore = firstTry ? scored.Score : FirstScoreOf(conversation);
            var dims = firstTry ? new Dictionary<string, int>(scored.Dimensions) : FirstDimsOf(conversation);
            results.Add(new RolePlayRules.TurnResult(scored.Passed, firstScore, dims));
            conversation.NextTurn(RolePlayRules.Serialize(results), now);

            string npcLine = conversation.IsEnded ? content.ClosingLine ?? "Thank you!" : turns[conversation.TurnIndex].NpcLine;
            string? npcLineTh = conversation.IsEnded ? content.ClosingLineTh : turns[conversation.TurnIndex].NpcLineTh;
            var (phrased, source, fallback) = await PhraseAsync(npc, content, turn, text, npcLine, scored.Passed ? "best" : null, cancellationToken).ConfigureAwait(false);
            string? correction = scored.Passed ? null : "ยังขาด: " + string.Join(", ", scored.Missing.Select(m => m.LabelTh + " (" + m.Any[0] + ")"));
            dto = Dto(conversation, step.QuestCode, npc, phrased, npcLineTh, content, scored.Passed, correction,
                scored.Passed ? null : turn.SampleAnswer, [.. scored.Dimensions.Select(d => new DimensionScoreDto(d.Key, d.Value))],
                offTopic, source, fallback, remaining, seed, results) with { Outcome = scored.Passed ? "passed" : "missed" };
        }
        else
        {
            conversation.FailTry(now, JsonSerializer.Serialize(new FirstTry(scored.Score, new Dictionary<string, int>(scored.Dimensions)), Json));
            string correction = "ยังขาด: " + string.Join(", ", scored.Missing.Select(m => m.LabelTh + " (" + m.Any[0] + ")"));
            dto = Dto(conversation, step.QuestCode, npc, "Sorry, could you say that again? " + turn.NpcLine,
                "ขอโทษนะ พูดอีกครั้งได้ไหม " + turn.NpcLineTh, content, false, correction, null,
                [.. scored.Dimensions.Select(d => new DimensionScoreDto(d.Key, d.Value))], offTopic, "offline", fallback: false, remaining, seed) with { Outcome = "retry" };
        }

        return await SaveAsync(conversation, clientId, dto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConversationTurnDto>> SaveAsync(AiConversation conversation, string? clientId, ConversationTurnDto dto, CancellationToken cancellationToken)
    {
        conversation.Remember(clientId, JsonSerializer.Serialize(dto, Json));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new Error(ErrorType.Conflict, "concurrent_update", "Another message was answered at the same time. Send it again.");
        }

        return dto;
    }

    private static int FirstScoreOf(AiConversation conversation) => FirstTryOf(conversation)?.Score ?? 0;

    private static Dictionary<string, int> FirstDimsOf(AiConversation conversation) => FirstTryOf(conversation)?.Dimensions ?? new Dictionary<string, int>(StringComparer.Ordinal);

    private static FirstTry? FirstTryOf(AiConversation conversation)
    {
        try
        {
            return conversation.FirstTryJson is { } json ? JsonSerializer.Deserialize<FirstTry>(json, Json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<(string Text, string Source, bool Fallback)> PhraseAsync(
        NpcInfo npc, QuestStepContent content, QuestStepContent.RolePlayTurn answered, string playerText, string scripted, string? quality, CancellationToken cancellationToken)
    {
        if (providers.ChatIsOffline) return (scripted, "offline", false);

        var options = providers.Options;
        var context = new NpcChatContext(npc.Name, npc.Role, content.Scenario ?? string.Empty, string.Empty,
            answered.NpcLine, [.. answered.Choices ?? []], playerText, scripted, quality);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            var raw = await providers.Chat.ReplyAsync(context, timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
            var clean = string.Join(' ', (raw ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (clean.Length == 0 || SafetyGuard.Check(clean).Count > 0) return (scripted, "offline", true);
            if (clean.Length > options.MaxReplyLength) clean = clean[..options.MaxReplyLength].TrimEnd() + "…";
            return (clean, providers.Chat.Name.ToLowerInvariant(), false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogProviderTimeout(logger, providers.Chat.Name, options.TimeoutSeconds);
            return (scripted, "offline", true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogProviderFailed(logger, providers.Chat.Name, ex);
            return (scripted, "offline", true);
        }
    }

    private static ConversationTurnDto Dto(
        AiConversation c, string questCode, NpcInfo npc, string npcText, string? npcTextTh, QuestStepContent content,
        bool? turnPassed, string? correction, string? modelAnswer, IReadOnlyList<DimensionScoreDto> dims, IReadOnlyList<string> flags,
        string source, bool fallback, int remaining, string? seed = null, IReadOnlyList<RolePlayRules.TurnResult>? results = null)
    {
        var turns = content.Turns ?? [];
        bool ended = c.IsEnded;
        var current = ended ? null : turns[c.TurnIndex];
        var all = results ?? RolePlayRules.Deserialize(c.ResultsJson);
        bool passed = ended && RolePlayRules.Summarize(all, c.TurnCount).Passed;
        var choices = current is not null && RolePlayRules.ShowChoices(c.Mode, c.TurnTries)
            ? RolePlayRules.Choices(current, seed ?? questCode + "|" + c.StepOrder)
            : [];
        return new ConversationTurnDto(
            c.AiConversationId.ToString(),
            questCode,
            c.StepOrder,
            npc.Code,
            npc.Name,
            c.Mode,
            Math.Min(c.TurnIndex + 1, c.TurnCount),
            c.TurnCount,
            npcText,
            npcTextTh,
            current is not null && RolePlayRules.ShowHint(c.Mode, c.TurnTries) ? current.HintTh : null,
            choices,
            turnPassed,
            correction,
            modelAnswer,
            dims,
            RolePlayRules.NextStepTh(all, ended),
            flags,
            ended,
            passed,
            source,
            fallback,
            remaining);
    }

    private async Task<NpcInfo> NpcAsync(string? npcCode, CancellationToken cancellationToken)
    {
        var code = npcCode ?? string.Empty;
        var npc = await db.Npcs.AsNoTracking().Where(n => n.NpcCode == code)
            .Select(n => new { n.NpcCode, n.DisplayName, n.Role })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return npc is null ? new NpcInfo(code, code, string.Empty) : new NpcInfo(npc.NpcCode, npc.DisplayName, npc.Role.ToString());
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private static Error PlayerNotFound() => new(ErrorType.NotFound, "player_not_found", "No player exists for this account.");

    private static Error ConversationNotFound() => new(ErrorType.NotFound, "conversation_not_found", "Conversation not found.");

    private static Error Unavailable() => new(ErrorType.Unavailable, "quest_unavailable", "This quest step is temporarily unavailable.");

    private sealed record NpcInfo(string Code, string Name, string Role);

    private sealed record FirstTry(int Score, Dictionary<string, int> Dimensions);

    [LoggerMessage(Level = LogLevel.Error, Message = "Quest {QuestCode} step {StepOrder} has no role-play turns.")]
    private static partial void LogInvalidContent(ILogger logger, string questCode, int stepOrder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Role-play message in {QuestCode} was flagged: {Flags}")]
    private static partial void LogFlagged(ILogger logger, string questCode, string flags);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Chat provider {Provider} did not answer within {Seconds}s; using the scripted line.")]
    private static partial void LogProviderTimeout(ILogger logger, string provider, int seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Chat provider {Provider} failed; using the scripted line.")]
    private static partial void LogProviderFailed(ILogger logger, string provider, Exception exception);
}
