using LanguageQuest.Domain.Achievements;
using LanguageQuest.Domain.Common;

namespace LanguageQuest.Infrastructure.Persistence.Seed;

/// <summary>
/// Master data that ships with the schema (applied by EF Core migrations via HasData):
/// languages, MVP zones/locations, the initial quest catalog (handoff §3) and the steps of
/// the vertical-slice quest CITY-001 "Order Coffee".
/// Rules: IDs are fixed and never reused; changing a row here produces a new migration.
/// </summary>
internal static class SeedData
{
    public const int English = 1;
    public const int Japanese = 2;
    public const int Korean = 3;

    public const int ZoneHome = 1;
    public const int ZoneSchool = 2;
    public const int ZoneCity = 3;
    public const int ZoneOffice = 4;
    public const int ZoneTravel = 5; // MVP2 M2.2
    public const int ZoneCareer = 6; // MVP2 M2.4
    public const int ZoneBusiness = 7;
    public const int ZoneCommunity = 8; // world expansion

    public const int LocHouse = 1;
    public const int LocClassroom = 2;
    public const int LocCoffeeShop = 3;
    public const int LocStore = 4;
    public const int LocStreet = 5;
    public const int LocWorkspace = 6;
    public const int LocMeetingRoom = 7;
    public const int LocRestaurant = 8; // MVP2 M2.2
    public const int LocAirport = 9;
    public const int LocHotel = 10;
    public const int LocTourDesk = 11;
    public const int LocCareerCenter = 12; // MVP2 M2.4
    public const int LocInterviewRoom = 13;
    public const int LocClientOffice = 14;
    public const int LocVendorOffice = 15;
    public const int LocLibrary = 16;
    public const int LocClinic = 17;
    public const int LocBank = 18;
    public const int LocPostOffice = 19;

    public const int QuestIntroduceYourself = 1;
    public const int QuestOrderCoffee = 5;

    public const int NpcFriendSam = 1;
    public const int NpcBarista = 2;

    public static readonly object[] Languages =
    [
        new { LanguageId = English, LanguageCode = "en", LanguageName = "English", IsActive = true },
        new { LanguageId = Japanese, LanguageCode = "ja", LanguageName = "Japanese", IsActive = false },
        new { LanguageId = Korean, LanguageCode = "ko", LanguageName = "Korean", IsActive = false },
    ];

    public static readonly object[] Zones =
    [
        Zone(ZoneHome, "HOME", "Home", "Your home: introduce yourself and talk about your day.", requiredLevel: 1, sort: 1),
        Zone(ZoneSchool, "SCHOOL", "School", "Talk to teachers and classmates, ask for help.", requiredLevel: 1, sort: 2),
        Zone(ZoneCity, "CITY", "City", "Order coffee, go shopping and ask for directions.", requiredLevel: 1, sort: 3),
        Zone(ZoneOffice, "OFFICE", "Office", "Workplace English: introductions, problems and meetings.", requiredLevel: 3, sort: 5),
        // MVP2 M2.2: world order HOME → SCHOOL → CITY → TRAVEL → OFFICE (MVP2 doc §2). Quests here are gated by prerequisites.
        Zone(ZoneTravel, "TRAVEL", "Travel", "Airports, hotels and day trips: polite requests and travel problems.", requiredLevel: 1, sort: 4),
        // MVP2 M2.4: B1–B2 zones. Quests here are gated by the B1/B2 checkpoints (prerequisites), not by level.
        Zone(ZoneCareer, "CAREER", "Career Center", "Skills, interviews and proposals for your career.", requiredLevel: 1, sort: 6),
        Zone(ZoneBusiness, "BUSINESS", "Business District", "Clients, vendors and customers: briefs, negotiation and complaints.", requiredLevel: 1, sort: 7),
        Zone(ZoneCommunity, "COMMUNITY", "Community Services", "Clinic, bank and post office: everyday services.", requiredLevel: 1, sort: 8),
    ];

    public static readonly object[] Locations =
    [
        Location(LocHouse, ZoneHome, "HOME_HOUSE", "Player's House", "Locations/Home/House", 1),
        Location(LocClassroom, ZoneSchool, "SCHOOL_CLASSROOM", "Classroom", "Locations/School/Classroom", 1),
        Location(LocCoffeeShop, ZoneCity, "CITY_COFFEE_SHOP", "Coffee Shop", "Locations/City/CoffeeShop", 1),
        Location(LocStore, ZoneCity, "CITY_STORE", "Convenience Store", "Locations/City/Store", 2),
        Location(LocStreet, ZoneCity, "CITY_STREET", "Main Street", "Locations/City/Street", 3),
        Location(LocWorkspace, ZoneOffice, "OFFICE_WORKSPACE", "Office Workspace", "Locations/Office/Workspace", 1),
        Location(LocMeetingRoom, ZoneOffice, "OFFICE_MEETING_ROOM", "Meeting Room", "Locations/Office/MeetingRoom", 2),
        Location(LocRestaurant, ZoneCity, "CITY_RESTAURANT", "Restaurant", "Locations/City/Restaurant", 4),
        Location(LocAirport, ZoneTravel, "TRAVEL_AIRPORT", "Airport", "Locations/Travel/Airport", 1),
        Location(LocHotel, ZoneTravel, "TRAVEL_HOTEL", "Hotel", "Locations/Travel/Hotel", 2),
        Location(LocTourDesk, ZoneTravel, "TRAVEL_TOUR_DESK", "Tour Desk", "Locations/Travel/TourDesk", 3),
        Location(LocCareerCenter, ZoneCareer, "CAREER_CENTER", "Career Center", "Locations/Career/Center", 1),
        Location(LocInterviewRoom, ZoneCareer, "CAREER_INTERVIEW_ROOM", "Interview Room", "Locations/Career/InterviewRoom", 2),
        Location(LocClientOffice, ZoneBusiness, "BUSINESS_CLIENT_OFFICE", "Client Office", "Locations/Business/ClientOffice", 1),
        Location(LocVendorOffice, ZoneBusiness, "BUSINESS_VENDOR_OFFICE", "Vendor Office", "Locations/Business/VendorOffice", 2),
        Location(LocLibrary, ZoneSchool, "SCHOOL_LIBRARY", "Library", "Locations/School/Library", 2),
        Location(LocClinic, ZoneCommunity, "COMMUNITY_CLINIC", "Clinic", "Locations/Community/Clinic", 1),
        Location(LocBank, ZoneCommunity, "COMMUNITY_BANK", "Bank", "Locations/Community/Bank", 2),
        Location(LocPostOffice, ZoneCommunity, "COMMUNITY_POST_OFFICE", "Post Office", "Locations/Community/PostOffice", 3),
    ];

    // Rewards by level: A1 = 50 EXP / 10 coins, A2 = 80 / 15, B1 = 120 / 25.
    public static readonly object[] Quests =
    [
        Quest(1, LocHouse, "HOME-001", "Introduce Yourself", "Say hello and tell people your name, age and where you are from.", CefrLevel.A1, QuestType.Story, 1),
        Quest(2, LocHouse, "HOME-002", "Daily Routine", "Learn words for your day and describe what you do every morning.", CefrLevel.A1, QuestType.Vocabulary, 2),
        Quest(3, LocClassroom, "SCHOOL-001", "Talk to a Teacher", "Greet your teacher and answer simple questions in class.", CefrLevel.A1, QuestType.Story, 3),
        Quest(4, LocClassroom, "SCHOOL-002", "Ask for Help", "Politely ask a teacher or classmate to help you.", CefrLevel.A2, QuestType.ProblemSolving, 4),
        Quest(QuestOrderCoffee, LocCoffeeShop, "CITY-001", "Order Coffee", "Order a drink at the coffee shop: size, type and to go or for here.", CefrLevel.A1, QuestType.Story, 5),
        Quest(6, LocStore, "CITY-002", "Shopping", "Find items, ask about prices and pay at the store.", CefrLevel.A2, QuestType.Vocabulary, 6),
        Quest(7, LocStreet, "CITY-003", "Ask for Directions", "Ask how to get somewhere and understand the answer.", CefrLevel.A2, QuestType.Listening, 7),
        Quest(8, LocWorkspace, "OFFICE-001", "Introduce Yourself at Work", "Introduce yourself and your role to new colleagues.", CefrLevel.A2, QuestType.Story, 8),
        Quest(9, LocWorkspace, "OFFICE-002", "Report a Problem", "Explain a problem to your manager clearly and politely.", CefrLevel.B1, QuestType.ProblemSolving, 9),
        Quest(10, LocMeetingRoom, "OFFICE-003", "Attend a Meeting", "Follow a short meeting and give your opinion.", CefrLevel.B1, QuestType.Speaking, 10),
    ];

    /// <summary>
    /// CITY-001 vertical slice (handoff §3): dialogue → vocabulary → multiple choice → optional speaking.
    /// ContentJson may contain answers (e.g. correctOptionId); it is never sent to the client as-is —
    /// the quest engine (Phase 5) will evaluate answers on the server.
    /// </summary>
    public static readonly object[] QuestSteps =
    [
        Step(1, QuestOrderCoffee, 1, QuestStepType.Dialogue,
            "Talk to Mia the barista and order a drink.",
            """{"npcCode":"BARISTA","dialogueCode":"DLG-CITY-001-ORDER","lines":[{"speaker":"BARISTA","text":"Hi! Welcome to Bean There. What can I get for you?","translationTh":"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ"}]}"""),
        Step(2, QuestOrderCoffee, 2, QuestStepType.Vocabulary,
            "Learn the words you need to order a drink.",
            """{"words":[{"word":"latte","meaningTh":"ลาเต้ (กาแฟใส่นม)","example":"Can I have a latte, please?"},{"word":"small","meaningTh":"เล็ก","example":"A small coffee, please."},{"word":"large","meaningTh":"ใหญ่","example":"I'd like a large tea."},{"word":"to go","meaningTh":"กลับบ้าน / ใส่แก้วกลับ","example":"Is that for here or to go?"},{"word":"please","meaningTh":"กรุณา (คำสุภาพ)","example":"One coffee, please."}]}"""),
        Step(3, QuestOrderCoffee, 3, QuestStepType.MultipleChoice,
            "Choose the most polite way to order.",
            """{"question":"The barista asks: \"What can I get for you?\" How do you order a small latte politely?","options":[{"id":"a","text":"Give me latte."},{"id":"b","text":"Can I have a small latte, please?"},{"id":"c","text":"Latte small now."}],"correctOptionId":"b","mistakeType":"Politeness","hintTh":"ใช้ Can I have ... , please? เพื่อความสุภาพ"}"""),
        Step(4, QuestOrderCoffee, 4, QuestStepType.Speaking,
            "Say your order out loud (or type it).",
            """{"prompt":"Order a large coffee to go.","expectedPhrases":["large coffee","to go","please"],"sampleAnswer":"Can I have a large coffee to go, please?","allowTextFallback":true}"""),
    ];

    /// <summary>Phase 4 NPCs (handoff §5 roles). Barista = Shopkeeper role.</summary>
    public static readonly object[] Npcs =
    [
        new { NpcId = NpcFriendSam, NpcCode = "FRIEND_SAM", DisplayName = "Sam", Role = NpcRole.Friend, LocationId = LocHouse, SortOrder = 1, IsActive = true },
        new { NpcId = NpcBarista, NpcCode = "BARISTA", DisplayName = "Mia", Role = NpcRole.Shopkeeper, LocationId = LocCoffeeShop, SortOrder = 1, IsActive = true },
    ];

    /// <summary>
    /// Guided conversations (Phase 4). ContentJson follows Application.Dialogues.DialogueContent and is
    /// validated by a unit test. Poor answers loop back with Thai feedback so the player can try again.
    /// </summary>
    public static readonly object[] Dialogues =
    [
        Dialogue(1, "DLG-HOME-001-HELLO", NpcFriendSam, QuestIntroduceYourself, CefrLevel.A1, "Meet Your Neighbor",
            """
            {"startNodeId":"hello","nodes":[
            {"id":"hello","text":"Hi! I'm Sam, your neighbor. Are you new here?","translationTh":"สวัสดี! ฉันชื่อแซม เป็นเพื่อนบ้านของคุณ คุณเพิ่งย้ายมาใหม่หรือเปล่า","hintTh":"แซมถามว่าคุณเพิ่งมาใหม่ไหม ตอบรับและทักทายกลับ","choices":[
             {"id":"a","text":"Yes, I just moved in. Nice to meet you!","translationTh":"ใช่ ฉันเพิ่งย้ายเข้ามา ยินดีที่ได้รู้จัก!","quality":"best","feedbackTh":"เยี่ยม! ตอบคำถามและทักทายอย่างเป็นมิตร","next":"from"},
             {"id":"b","text":"Yes.","translationTh":"ใช่","quality":"ok","feedbackTh":"ถูกต้อง แต่เพิ่ม Nice to meet you! จะฟังเป็นมิตรขึ้น","next":"from"},
             {"id":"c","text":"I am fine, thank you.","translationTh":"ฉันสบายดี ขอบคุณ","quality":"poor","feedbackTh":"แซมถามว่าคุณมาใหม่ไหม ไม่ได้ถามว่าสบายดีไหม ลองอีกครั้ง","next":"hello"}]},
            {"id":"from","text":"Nice to meet you too! Where are you from?","translationTh":"ยินดีที่ได้รู้จักเช่นกัน! คุณมาจากที่ไหน","hintTh":"ใช้ I'm from ... เพื่อบอกว่ามาจากที่ไหน","choices":[
             {"id":"a","text":"I'm from Thailand.","translationTh":"ฉันมาจากประเทศไทย","quality":"best","feedbackTh":"ถูกต้อง! I'm from + ประเทศ/เมือง","next":"bye"},
             {"id":"b","text":"From Thailand.","translationTh":"จากประเทศไทย","quality":"ok","feedbackTh":"เข้าใจได้ แต่ประโยคเต็มคือ I'm from Thailand.","next":"bye"},
             {"id":"c","text":"I'm twenty years old.","translationTh":"ฉันอายุยี่สิบปี","quality":"poor","feedbackTh":"แซมถามว่ามาจากที่ไหน ไม่ได้ถามอายุ ลองอีกครั้ง","next":"from"}]},
            {"id":"bye","text":"Welcome to the neighborhood! See you around.","translationTh":"ยินดีต้อนรับสู่ละแวกนี้! แล้วเจอกันนะ","end":true}]}
            """),
        Dialogue(2, "DLG-CITY-001-ORDER", NpcBarista, QuestOrderCoffee, CefrLevel.A1, "Order Coffee",
            """
            {"startNodeId":"greet","nodes":[
            {"id":"greet","text":"Hi! Welcome to Bean There. What can I get for you?","translationTh":"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ","hintTh":"สั่งอย่างสุภาพด้วย Can I have ..., please? หรือ I'd like ..., please.","choices":[
             {"id":"a","text":"Can I have a latte, please?","translationTh":"ขอลาเต้หนึ่งแก้วได้ไหมคะ/ครับ","quality":"best","feedbackTh":"สุภาพและเป็นธรรมชาติมาก!","next":"size"},
             {"id":"b","text":"Give me latte.","translationTh":"เอาลาเต้มา","quality":"poor","feedbackTh":"ฟังดูห้วนไปหน่อย ลองใช้ Can I have ..., please?","next":"greet"},
             {"id":"c","text":"I'd like a latte, please.","translationTh":"ฉันอยากได้ลาเต้หนึ่งแก้ว","quality":"best","feedbackTh":"ดีมาก! I'd like ... เป็นวิธีสั่งที่สุภาพ","next":"size"}]},
            {"id":"size","text":"Sure! What size would you like? Small or large?","translationTh":"ได้เลยค่ะ รับขนาดไหนคะ เล็กหรือใหญ่","hintTh":"เลือกขนาด: small = เล็ก, large = ใหญ่","choices":[
             {"id":"a","text":"Small, please.","translationTh":"เล็กค่ะ/ครับ","quality":"best","feedbackTh":"ถูกต้องและสุภาพ!","next":"place"},
             {"id":"b","text":"Small.","translationTh":"เล็ก","quality":"ok","feedbackTh":"เข้าใจได้ เติม please จะสุภาพขึ้น","next":"place"},
             {"id":"c","text":"Yes.","translationTh":"ใช่","quality":"poor","feedbackTh":"คำถามนี้ให้เลือกขนาด ตอบ Small หรือ Large","next":"size"}]},
            {"id":"place","text":"Is that for here or to go?","translationTh":"ทานที่นี่หรือรับกลับคะ","hintTh":"for here = ทานที่ร้าน, to go = ใส่แก้วกลับ","choices":[
             {"id":"a","text":"To go, please.","translationTh":"รับกลับค่ะ/ครับ","quality":"best","feedbackTh":"ถูกต้อง! to go = รับกลับ","next":"pay"},
             {"id":"b","text":"For here, please.","translationTh":"ทานที่นี่ค่ะ/ครับ","quality":"best","feedbackTh":"ถูกต้อง! for here = ทานที่ร้าน","next":"pay"},
             {"id":"c","text":"I go.","translationTh":"ฉันไป","quality":"poor","feedbackTh":"ใช้ To go, please. เมื่ออยากรับกลับ","next":"place"}]},
            {"id":"pay","text":"That's three fifty, please.","translationTh":"ทั้งหมด 3.50 ค่ะ","hintTh":"ยื่นเงินพร้อมพูด Here you are.","choices":[
             {"id":"a","text":"Here you are.","translationTh":"นี่ค่ะ/ครับ","quality":"best","feedbackTh":"สมบูรณ์แบบ! Here you are. ใช้ตอนยื่นของให้","next":"bye"},
             {"id":"b","text":"Here.","translationTh":"นี่","quality":"ok","feedbackTh":"เข้าใจได้ แต่ Here you are. สุภาพกว่า","next":"bye"},
             {"id":"c","text":"How much?","translationTh":"เท่าไหร่","quality":"poor","feedbackTh":"พนักงานบอกราคาแล้ว: three fifty = 3.50","next":"pay"}]},
            {"id":"bye","text":"Thank you! Your latte will be ready in a minute. Have a nice day!","translationTh":"ขอบคุณค่ะ ลาเต้จะได้ในอีกสักครู่ ขอให้เป็นวันที่ดีนะคะ","end":true}]}
            """),
    ];

    /// <summary>
    /// Vocabulary bank (Phase 6). Words are stored lower case; quest vocabulary steps match them by text.
    /// Pronunciation = Thai reading (คำอ่าน), not IPA: the players read Thai and the UI font has no IPA symbols.
    /// </summary>
    public static readonly object[] Vocabulary =
    [
        Word(1, "latte", "ลา-เต้", "ลาเต้ (กาแฟใส่นม)", "Can I have a latte, please?", "Cafe"),
        Word(2, "small", "สมอล", "เล็ก", "A small coffee, please.", "Cafe"),
        Word(3, "large", "ลาร์จ", "ใหญ่", "I'd like a large tea.", "Cafe"),
        Word(4, "to go", "ทู โกว", "ใส่แก้วกลับบ้าน", "Is that for here or to go?", "Cafe"),
        Word(5, "please", "พลีซ", "กรุณา (คำสุภาพ)", "One coffee, please.", "Polite"),
        Word(6, "for here", "ฟอร์ เฮียร์", "ทานที่ร้าน", "For here, please.", "Cafe"),
        Word(7, "here you are", "เฮียร์ ยู อาร์", "นี่ค่ะ/ครับ (ตอนยื่นของให้)", "Here you are.", "Polite"),
        Word(8, "coffee", "คอฟ-ฟี่", "กาแฟ", "I drink coffee every morning.", "Cafe"),
        Word(9, "neighbor", "เน-เบอร์", "เพื่อนบ้าน", "Sam is my neighbor.", "People"),
        Word(10, "nice to meet you", "ไนซ์ ทู มีท ยู", "ยินดีที่ได้รู้จัก", "Hi, I'm Oum. Nice to meet you!", "Greetings"),
        Word(11, "where are you from", "แวร์ อาร์ ยู ฟรอม", "คุณมาจากที่ไหน", "Where are you from? I'm from Thailand.", "Greetings"),
        Word(12, "welcome", "เวล-คัม", "ยินดีต้อนรับ", "Welcome to the neighborhood!", "Greetings"),
    ];

    private static object Word(int id, string word, string pronunciation, string meaningTh, string example, string category) => new
    {
        VocabularyId = id,
        LanguageId = English,
        Word = word,
        Pronunciation = pronunciation,
        MeaningTh = meaningTh,
        ExampleSentence = example,
        AudioUrl = (string?)null,
        LevelCode = CefrLevel.A1,
        Category = category,
        IsActive = true,
    };

    private static object Zone(int id, string code, string name, string description, int requiredLevel, int sort) => new
    {
        ZoneId = id,
        ZoneCode = code,
        ZoneName = name,
        Description = description,
        RequiredLevel = requiredLevel,
        SortOrder = sort,
        IsActive = true,
    };

    private static object Location(int id, int zoneId, string code, string name, string assetKey, int sort) => new
    {
        LocationId = id,
        ZoneId = zoneId,
        LocationCode = code,
        LocationName = name,
        AssetKey = assetKey,
        SortOrder = sort,
        IsActive = true,
    };

    private static object Quest(int id, int locationId, string code, string title, string description,
        CefrLevel level, QuestType type, int sort)
    {
        var (exp, coins) = level switch
        {
            CefrLevel.A1 => (50, 10),
            CefrLevel.A2 => (80, 15),
            _ => (120, 25),
        };

        return new
        {
            QuestId = id,
            LocationId = locationId,
            QuestCode = code,
            LanguageId = English,
            LevelCode = level,
            QuestType = type,
            Title = title,
            Description = description,
            RewardExp = exp,
            RewardCoins = coins,
            SortOrder = sort,
            IsActive = true,
        };
    }

    /// <summary>Achievements (Phase 8): data-driven criterion + target; EXP granted once by the backend.</summary>
    public static readonly object[] Achievements =
    [
        Achievement(1, "FIRST_QUEST", "First Quest", "เควสต์แรก", "ทำเควสต์สำเร็จ 1 เควสต์", AchievementCriterion.QuestsCompleted, 1, 20),
        Achievement(2, "WORDS_5", "Word Collector", "นักสะสมคำศัพท์", "เรียนคำศัพท์ครบ 5 คำ", AchievementCriterion.WordsLearned, 5, 10),
        Achievement(3, "REVIEW_10", "Review Habit", "ขยันทบทวน", "ทบทวนคำศัพท์ครบ 10 ครั้ง", AchievementCriterion.ReviewsAnswered, 10, 20),
        Achievement(4, "FREE_TALK_1", "Small Talk", "คุยเก่ง", "คุยอิสระกับ NPC จนจบบทสนทนา 1 ครั้ง", AchievementCriterion.FreeTalksCompleted, 1, 20),
        Achievement(5, "LEVEL_2", "Level Up", "เลเวลอัป", "ถึงเลเวล 2", AchievementCriterion.PlayerLevel, 2, 10),
        Achievement(6, "MASTER_1", "Word Master", "จำแม่น", "จำคำศัพท์ได้แม่นที่สุด (กล่อง 5) 1 คำ", AchievementCriterion.WordsMastered, 1, 30),
    ];

    private static object Achievement(int id, string code, string name, string nameTh, string descriptionTh,
        AchievementCriterion criterion, int target, int rewardExp) => new
    {
        AchievementId = id,
        AchievementCode = code,
        AchievementName = name,
        NameTh = nameTh,
        DescriptionTh = descriptionTh,
        Criterion = criterion,
        Target = target,
        RewardExp = rewardExp,
        SortOrder = id,
        IsActive = true,
    };

    private static object Dialogue(int id, string code, int npcId, int? questId, CefrLevel level, string title, string contentJson) => new
    {
        DialogueId = id,
        DialogueCode = code,
        NpcId = npcId,
        LanguageId = English,
        QuestId = questId,
        LevelCode = level,
        Mode = ConversationMode.Guided,
        Title = title,
        ContentJson = contentJson.ReplaceLineEndings(string.Empty),
        SortOrder = 1,
        IsActive = true,
    };

    private static object Step(int id, int questId, int order, QuestStepType type, string instruction, string contentJson) => new
    {
        QuestStepId = id,
        QuestId = questId,
        StepOrder = order,
        StepType = type,
        Instruction = instruction,
        ContentJson = contentJson,
    };
}
