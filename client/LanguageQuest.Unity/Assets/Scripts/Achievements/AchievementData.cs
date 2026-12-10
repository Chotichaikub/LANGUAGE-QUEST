// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Achievements
{
    // Mirrors LanguageQuest.Application.Achievements DTOs (camelCase JSON, JsonUtility field names). Engine-independent.

    /// <summary>"newAchievements" items in quest completion, review and free-talk responses.</summary>
    [Serializable]
    public sealed class AchievementEarnedData
    {
        public string code;
        public string name;
        public string nameTh;
        public string descriptionTh;
        public int rewardExp;
    }

    /// <summary>GET /api/v1/achievements item.</summary>
    [Serializable]
    public sealed class AchievementData
    {
        public string code;
        public string name;
        public string nameTh;
        public string descriptionTh;
        public int rewardExp;
        public string criterion;
        public int target;
        public int current;
        public bool earned;
        public string earnedAt;
    }

    [Serializable]
    public sealed class AchievementListData
    {
        public AchievementData[] items;
    }

    [Serializable]
    public sealed class DashboardPlayerData
    {
        public int playerLevel;
        public long totalExp;
        public long coins;
        public long expForNextLevel;
    }

    /// <summary>GET /api/v1/players/me/dashboard.</summary>
    [Serializable]
    public sealed class DashboardData
    {
        public string characterName;
        public DashboardPlayerData player;
        public int questsCompleted;
        public int questsAvailable;
        public int wordsLearned;
        public int wordsMastered;
        public int reviewsAnswered;
        public int freeTalksCompleted;
        public int achievementsEarned;
        public int achievementsTotal;
    }
}
