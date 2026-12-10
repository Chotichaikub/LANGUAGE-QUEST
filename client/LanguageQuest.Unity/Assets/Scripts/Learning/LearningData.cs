// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Learning
{
    // Mirrors LanguageQuest.Application.Learning DTOs (camelCase JSON, JsonUtility field names). Engine-independent.

    [Serializable]
    public sealed class ReviewQueueData
    {
        public int dueCount;
        public string nextDueAt;
        public ReviewItemData[] items;
    }

    [Serializable]
    public sealed class ReviewItemData
    {
        public int vocabularyId;
        public string word;
        public string pronunciation;
        public string exampleSentence;
        public int box;
        public string nextReviewAt;
        public ReviewOptionData[] options;
    }

    [Serializable]
    public sealed class ReviewOptionData
    {
        public int vocabularyId;
        public string meaningTh;
    }

    [Serializable]
    public sealed class ReviewAnswerData
    {
        public int vocabularyId;
        public int chosenVocabularyId;
    }

    [Serializable]
    public sealed class ReviewResultData
    {
        public int vocabularyId;
        public bool correct;
        public string word;
        public string meaningTh;
        public string exampleSentence;
        public int box;
        public int masteryScore;
        public string nextReviewAt;
        public LanguageQuest.Client.Achievements.AchievementEarnedData[] newAchievements;
    }

    [Serializable]
    public sealed class LearningProgressData
    {
        public SkillProgressData[] skills;
        public VocabularySummaryData vocabulary;
        public MistakeSummaryData[] recentMistakes;
    }

    [Serializable]
    public sealed class SkillProgressData
    {
        public string skill;
        public int score;
        public int attempts;
    }

    [Serializable]
    public sealed class VocabularySummaryData
    {
        public int learned;
        public int mastered;
        public int due;
    }

    [Serializable]
    public sealed class MistakeSummaryData
    {
        public string mistakeType;
        public int count;
    }

    [Serializable]
    public sealed class RecommendationData
    {
        public string kind;
        public string questCode;
        public string title;
        public string reasonTh;
        public string skill;
    }

    /// <summary>GET /learning/recommendations returns an array; ApiJson.WrapArray turns it into {"items": [...]}.</summary>
    [Serializable]
    public sealed class RecommendationListData
    {
        public RecommendationData[] items;
    }
}
