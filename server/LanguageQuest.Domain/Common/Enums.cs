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

    /// <summary>MVP2: match words with meanings (pairs).</summary>
    MatchVocabulary = 7,

    /// <summary>MVP2: put shuffled word tiles in the right order.</summary>
    ArrangeSentence = 8,

    /// <summary>MVP2 M2.5: a scenario-bounded conversation with an NPC, turn by turn (choose or type).</summary>
    RolePlay = 9,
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

/// <summary>NPC roles from handoff §5 "NPC Roles". The role shapes tone and, later, the AI persona.</summary>
public enum NpcRole
{
    Teacher = 1,
    Friend = 2,
    Shopkeeper = 3,
    Colleague = 4,
    Manager = 5,
    Customer = 6,

    // MVP2 M2.2 (MVP2 doc §2 NPC roles)
    Family = 7,
    Roommate = 8,
    Classmate = 9,
    Waiter = 10,
    Cashier = 11,
    Receptionist = 12,
    AirportStaff = 13,
    Local = 14,
    ServiceStaff = 15,
    TourGuide = 16,

    // MVP2 M2.4 (B1–B2 roles)
    Recruiter = 17,
    Interviewer = 18,
    Stakeholder = 19,
    Client = 20,
    Vendor = 21,

    // M2.6 (C1)
    Executive = 22,
    Partner = 23,
    Professor = 24,

    // World expansion (Community Services, School library)
    Librarian = 25,
    Doctor = 26,
    BankClerk = 27,
    PostalClerk = 28,
}

/// <summary>Interaction modes from handoff §5. Guided = player picks answers; Free = AI conversation (Phase 7).</summary>
public enum ConversationMode
{
    Guided = 1,
    Free = 2,
}
