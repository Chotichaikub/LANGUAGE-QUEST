// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Quest
{
    // Mirrors LanguageQuest.Application.Quests DTOs (camelCase JSON, JsonUtility field names). Engine-independent.
    // JsonUtility reads JSON null strings as "" and missing arrays as empty — code must use IsNullOrEmpty.

    [Serializable]
    public sealed class QuestDetailData
    {
        public int questId;
        public string questCode;
        public string title;
        public string description;
        public string levelCode;
        public string questType;
        public string zoneCode;
        public string locationCode;
        public int rewardExp;
        public int rewardCoins;
        public string status;
        public int currentStepOrder;
        public int mistakeCount;
        public bool canComplete;
        public QuestStepData[] steps;

        // ---- MVP2 (M2.1) ----
        public string[] objectives;
        public string[] skills;
        public QuestScenarioData scenario;
        public int estimatedMinutes;
        public int passScore;
        public bool isCheckpoint;
        public string[] prerequisites;
        public string[] missingPrerequisites;
    }

    [Serializable]
    public sealed class QuestScenarioData
    {
        public string location;
        public string npcRole;
        public string npcCode;
        public string context;
    }

    [Serializable]
    public sealed class QuestStepData
    {
        public int stepOrder;
        public string stepType;
        public string instruction;
        public string npcCode;
        public string dialogueCode;
        public VocabularyWordData[] words;
        public string question;
        public ChoiceOptionData[] options;
        public string hintTh;
        public string prompt;
        public bool allowTextFallback;

        // ---- MVP2 (M2.1) ----
        public string stepKey;
        public string transcript;
        public string stimulusKey;
        public ChoiceOptionData[] matchLeft;
        public ChoiceOptionData[] matchRight;
        public ChoiceOptionData[] tiles;
    }

    [Serializable]
    public sealed class VocabularyWordData
    {
        public string word;
        public string meaningTh;
        public string example;
    }

    [Serializable]
    public sealed class ChoiceOptionData
    {
        public string id;
        public string text;
    }

    /// <summary>Body of POST /quests/{quest}/steps/{n}/submit (JsonUtility writes every field; the server reads what the step needs).</summary>
    [Serializable]
    public sealed class SubmitStepData
    {
        public bool completed;
        public string optionId;
        public string text;

        /// <summary>MatchVocabulary: "leftId:rightId" items.</summary>
        public string[] matches;

        /// <summary>ArrangeSentence: tile ids in the chosen order.</summary>
        public string[] order;
    }

    [Serializable]
    public sealed class StepResultData
    {
        public int stepOrder;
        public bool passed;
        public bool alreadyPassed;
        public string feedbackTh;
        public string sampleAnswer;
        public int currentStepOrder;
        public int mistakeCount;
        public bool canComplete;

        // ---- MVP2 (M2.1) ----
        public int score;
        public DimensionScoreData[] dimensions;
    }

    [Serializable]
    public sealed class DimensionScoreData
    {
        public string name;
        public int score;
    }

    /// <summary>GET /quests/path: the learning path for the Quest Board.</summary>
    [Serializable]
    public sealed class QuestPathData
    {
        public QuestPathLevelData[] levels;
    }

    [Serializable]
    public sealed class QuestPathLevelData
    {
        public string levelCode;
        public int completed;
        public int total;
        public QuestPathItemData[] quests;
    }

    [Serializable]
    public sealed class QuestPathItemData
    {
        public string questCode;
        public string title;
        public string levelCode;
        public string zoneCode;
        public string npcRole;
        public int estimatedMinutes;
        public int rewardExp;
        public int rewardCoins;
        public string status;
        public bool playable;
        public bool isCheckpoint;
        public int stepCount;
        // "score" (int?, null until completed) is not mapped: JsonUtility has no nullable ints.
        public string[] skills;
        public string[] missingPrerequisites;
    }

    [Serializable]
    public sealed class PlayerStatsData
    {
        public int playerLevel;
        public long totalExp;
        public long coins;
        public long expForNextLevel;
    }

    [Serializable]
    public sealed class QuestCompletionData
    {
        public string questCode;
        public string status;
        public int score;
        public int rewardExp;
        public int rewardCoins;
        public bool alreadyCompleted;
        public bool leveledUp;
        public PlayerStatsData player;
        public LanguageQuest.Client.Achievements.AchievementEarnedData[] newAchievements;

        // ---- MVP2 M2.3 assessment ----
        public bool passed;
        public int passScore;
        public int attemptNumber;
        public bool isCheckpoint;
        public DimensionScoreData[] dimensions;
        public string[] strengthsTh;
        public string[] tipsTh;
        public ReviewItemData[] review;
    }

    [Serializable]
    public sealed class ReviewItemData
    {
        public int stepOrder;
        public string instruction;
        public string modelAnswer;
    }

    /// <summary>Subset of GET /players/me used by the HUD.</summary>
    [Serializable]
    public sealed class PlayerProfileData
    {
        public string characterName;
        public int playerLevel;
        public long totalExp;
        public long coins;
        public long expForNextLevel;
    }
}
