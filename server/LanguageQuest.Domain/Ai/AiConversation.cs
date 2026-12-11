namespace LanguageQuest.Domain.Ai;

public enum ConversationStatus
{
    Active = 1,
    Completed = 2,
    Abandoned = 3,
}

/// <summary>
/// MVP2 M2.5: one role-play conversation of a player on a quest step. Stores progress and scores only: the
/// player's messages are never stored (privacy). The quest step is passed by submitting the finished conversation;
/// the conversation itself never completes the quest or grants rewards.
/// </summary>
public sealed class AiConversation
{
    public const int MaxClientMessageIdLength = 64;

    private AiConversation()
    {
    }

    public Guid AiConversationId { get; private set; }

    public Guid PlayerId { get; private set; }

    public long PlayerQuestId { get; private set; }

    public int QuestId { get; private set; }

    public int StepOrder { get; private set; }

    /// <summary>guided | mixed | free (from the quest level).</summary>
    public string Mode { get; private set; } = string.Empty;

    public int TurnCount { get; private set; }

    /// <summary>0-based index of the NPC line being answered; equals TurnCount when the conversation ended.</summary>
    public int TurnIndex { get; private set; }

    /// <summary>Failed tries on the current line.</summary>
    public int TurnTries { get; private set; }

    /// <summary>All messages received (also flagged ones); limits the conversation. Concurrency token.</summary>
    public int MessageCount { get; private set; }

    public ConversationStatus Status { get; private set; }

    /// <summary>JSON list of finished lines: passed, first score, dimensions.</summary>
    public string ResultsJson { get; private set; } = "[]";

    /// <summary>Score and dimensions (JSON) of the first try on the current line, kept until the line ends.</summary>
    public string? FirstTryJson { get; private set; }

    /// <summary>Id of the last message and the answer sent for it, so a repeated request gets the same answer.</summary>
    public string? LastClientMessageId { get; private set; }

    public string? LastResponseJson { get; private set; }

    /// <summary>Set when the conversation was submitted to pass the quest step.</summary>
    public bool Submitted { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public bool IsEnded => TurnIndex >= TurnCount;

    public static AiConversation Start(Guid playerId, long playerQuestId, int questId, int stepOrder, string mode, int turnCount, DateTime nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnCount, 1);
        return new AiConversation
        {
            AiConversationId = Guid.NewGuid(),
            PlayerId = playerId,
            PlayerQuestId = playerQuestId,
            QuestId = questId,
            StepOrder = stepOrder,
            Mode = mode,
            TurnCount = turnCount,
            Status = ConversationStatus.Active,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };
    }

    public void CountMessage(DateTime nowUtc)
    {
        EnsureActive();
        MessageCount++;
        UpdatedAt = nowUtc;
    }

    /// <param name="firstTryJson">Scores of the try; kept only when it is the first try of the line.</param>
    public void FailTry(DateTime nowUtc, string? firstTryJson = null)
    {
        EnsureActive();
        if (TurnTries == 0) FirstTryJson = firstTryJson;
        TurnTries++;
        UpdatedAt = nowUtc;
    }

    /// <summary>Moves to the next NPC line with the finished line's results (JSON of all lines so far).</summary>
    public void NextTurn(string resultsJson, DateTime nowUtc)
    {
        EnsureActive();
        ArgumentException.ThrowIfNullOrWhiteSpace(resultsJson);
        ResultsJson = resultsJson;
        TurnIndex++;
        TurnTries = 0;
        FirstTryJson = null;
        if (IsEnded) Status = ConversationStatus.Completed;
        UpdatedAt = nowUtc;
    }

    public void Remember(string? clientMessageId, string responseJson)
    {
        LastClientMessageId = string.IsNullOrWhiteSpace(clientMessageId) ? null : clientMessageId.Trim();
        LastResponseJson = responseJson;
    }

    public void Abandon(DateTime nowUtc)
    {
        if (Status != ConversationStatus.Active) return;
        Status = ConversationStatus.Abandoned;
        UpdatedAt = nowUtc;
    }

    public void MarkSubmitted(DateTime nowUtc)
    {
        Submitted = true;
        UpdatedAt = nowUtc;
    }

    private void EnsureActive()
    {
        if (Status != ConversationStatus.Active) throw new InvalidOperationException("The conversation is not active.");
    }
}
