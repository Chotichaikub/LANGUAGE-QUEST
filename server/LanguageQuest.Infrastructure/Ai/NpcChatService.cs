using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Ai;

/// <summary>
/// AI gateway for NPC free talk (Phase 7). The dialogue graph (data) decides where the conversation goes
/// (<see cref="ScenarioMatcher"/>); a configured chat provider may only re-phrase the NPC's reply, inside a
/// time limit. Any provider failure → the scripted reply (Fallback = true). Daily quota per player.
/// </summary>
internal sealed partial class NpcChatService(
    LanguageQuestDbContext db,
    AiProviders providers,
    TimeProvider time,
    IAchievementService achievements,
    ILogger<NpcChatService> logger) : INpcChatService
{
    public async Task<Result<NpcChatResponse>> ChatAsync(Guid userId, string npcCode, NpcChatRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = providers.Options;
        var code = (npcCode ?? string.Empty).Trim().ToUpperInvariant();
        var nodeId = string.IsNullOrWhiteSpace(request.NodeId) ? null : request.NodeId.Trim();
        var message = (request.Message ?? string.Empty).Trim();

        if (nodeId is not null && message.Length == 0)
        {
            return Error.Validation("message", "Type something to say.");
        }

        if (message.Length > options.MaxMessageLength)
        {
            return Error.Validation("message", $"Message must be at most {options.MaxMessageLength} characters.");
        }

        if (await AiUsageMeter.PlayerIdAsync(db, userId, cancellationToken).ConfigureAwait(false) is not { } playerId)
        {
            return new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account.");
        }

        var npc = await db.Npcs.AsNoTracking()
            .Where(n => n.NpcCode == code && n.IsActive)
            .Select(n => new { n.NpcId, n.NpcCode, n.DisplayName, n.Role })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (npc is null)
        {
            return new Error(ErrorType.NotFound, "npc_not_found", $"NPC '{code}' does not exist.");
        }

        var dialogues = db.Dialogues.AsNoTracking().Where(d => d.NpcId == npc.NpcId && d.IsActive);
        if (!string.IsNullOrWhiteSpace(request.DialogueCode))
        {
            var dialogueCode = request.DialogueCode.Trim().ToUpperInvariant();
            dialogues = dialogues.Where(d => d.DialogueCode == dialogueCode);
        }
        else
        {
            dialogues = dialogues.Where(d => db.Languages.Any(l => l.LanguageId == d.LanguageId && l.LanguageCode == Language.English));
        }

        var dialogue = await dialogues
            .OrderBy(d => d.SortOrder).ThenBy(d => d.DialogueId)
            .Select(d => new { d.DialogueCode, d.Title, d.LevelCode, d.ContentJson })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (dialogue is null)
        {
            return new Error(ErrorType.NotFound, "dialogue_not_found", $"NPC '{code}' has no conversation for free talk.");
        }

        var (content, errors) = DialogueContent.Parse(dialogue.ContentJson);
        if (content is null)
        {
            LogInvalidContent(logger, dialogue.DialogueCode, string.Join("; ", errors));
            return new Error(ErrorType.Unavailable, "dialogue_unavailable", $"Conversation '{dialogue.DialogueCode}' is not available right now.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var usage = await AiUsageMeter.TodayAsync(db, playerId, now, cancellationToken).ConfigureAwait(false);

        if (nodeId is null)
        {
            // Greeting: scripted, free, not counted.
            var start = ScenarioMatcher.Start(content);
            return Response(npc.NpcCode, npc.DisplayName, dialogue.DialogueCode, start, start.Reply, "offline", fallback: false,
                Math.Max(0, options.DailyChatLimit - usage.ChatMessages));
        }

        if (usage.ChatMessages >= options.DailyChatLimit)
        {
            return new Error(ErrorType.TooManyRequests, "ai_daily_limit", $"Daily free-talk limit ({options.DailyChatLimit} messages) reached. Try again tomorrow.");
        }

        var turn = ScenarioMatcher.Answer(content, nodeId, message);
        if (turn is null)
        {
            return Error.Validation("nodeId", $"Unknown node '{nodeId}' in conversation '{dialogue.DialogueCode}'.");
        }

        string reply = turn.Reply;
        string source = "offline";
        bool fallback = false;
        if (!providers.ChatIsOffline)
        {
            source = providers.Chat.Name.ToLowerInvariant();
            var context = new NpcChatContext(npc.DisplayName, npc.Role.ToString(), dialogue.Title, dialogue.LevelCode.ToString(),
                turn.NpcLine, turn.ExpectedReplies, message, turn.Reply, turn.Choice?.Quality);
            var phrased = await TryProviderAsync(context, options, cancellationToken).ConfigureAwait(false);
            if (phrased is null)
            {
                source = "offline";
                fallback = true;
            }
            else
            {
                reply = phrased;
            }
        }

        usage.AddChatMessage(now);
        bool finished = turn.Ended && turn.Understood;
        if (finished) usage.AddFreeTalkCompleted(now);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var response = Response(npc.NpcCode, npc.DisplayName, dialogue.DialogueCode, turn, reply, source, fallback,
            Math.Max(0, options.DailyChatLimit - usage.ChatMessages));
        if (!finished) return response;

        var earned = await achievements.EvaluateAsync(playerId, cancellationToken).ConfigureAwait(false);
        return response with { NewAchievements = earned.Earned };
    }

    /// <summary>Provider reply, cleaned and limited; null on error, timeout or an empty answer.</summary>
    private async Task<string?> TryProviderAsync(NpcChatContext context, AiOptions options, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            var raw = await providers.Chat.ReplyAsync(context, timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
            var clean = string.Join(' ', (raw ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (clean.Length == 0) return null;
            return clean.Length <= options.MaxReplyLength ? clean : clean[..options.MaxReplyLength].TrimEnd() + "…";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogProviderTimeout(logger, providers.Chat.Name, options.TimeoutSeconds);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogProviderFailed(logger, providers.Chat.Name, ex);
            return null;
        }
    }

    private static NpcChatResponse Response(string npcCode, string npcName, string dialogueCode, ScenarioTurn turn, string reply, string source, bool fallback, int remaining) =>
        new(npcCode, npcName, dialogueCode, reply, turn.ReplyTh, turn.NodeId, turn.Ended, turn.Understood,
            turn.Choice?.Quality, turn.Choice?.FeedbackTh, turn.HintTh, turn.Suggestions, source, fallback, remaining);

    [LoggerMessage(Level = LogLevel.Error, Message = "Dialogue {DialogueCode} has invalid content: {Errors}")]
    private static partial void LogInvalidContent(ILogger logger, string dialogueCode, string errors);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Chat provider {Provider} did not answer within {Seconds}s; using the scripted reply.")]
    private static partial void LogProviderTimeout(ILogger logger, string provider, int seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Chat provider {Provider} failed; using the scripted reply.")]
    private static partial void LogProviderFailed(ILogger logger, string provider, Exception exception);
}
