namespace LanguageQuest.Domain.Common;

/// <summary>
/// CEFR level used as a learning reference only (not an official certification).
/// Stored as its name (e.g. "A1") in SQL Server.
/// </summary>
public enum CefrLevel
{
    A1 = 1,
    A2 = 2,
    B1 = 3,
    B2 = 4,
    C1 = 5,
}

/// <summary>Quest categories from handoff §4 "Quest Types".</summary>
public enum QuestType
{
    Story = 1,
    Daily = 2,
    Vocabulary = 3,
    Listening = 4,
    Speaking = 5,
    Writing = 6,
    ProblemSolving = 7,
    Boss = 8,
}

/// <summary>Kinds of step inside a quest. Content for each step is data (ContentJson), never game logic.</summary>
public enum QuestStepType
{
    Dialogue = 1,
    Vocabulary = 2,
    MultipleChoice = 3,
    Listening = 4,
    Speaking = 5,
    Writing = 6,
}

/// <summary>Quest states from handoff §4: LOCKED → AVAILABLE → IN_PROGRESS → COMPLETED (+ optional FAILED).</summary>
public enum QuestStatus
{
    Locked = 1,
    Available = 2,
    InProgress = 3,
    Completed = 4,
    Failed = 5,
}
