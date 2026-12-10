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
