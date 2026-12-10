// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Ai
{
    // Mirrors LanguageQuest.Application.Ai DTOs (camelCase JSON, JsonUtility field names). Engine-independent.

    /// <summary>POST /api/v1/npcs/{code}/chat. JsonUtility writes "" for nulls: the server treats "" like null (nodeId "" = start).</summary>
    [Serializable]
    public sealed class NpcChatRequestData
    {
        public string message;
        public string nodeId;
        public string dialogueCode;
    }

    [Serializable]
    public sealed class NpcChatResponseData
    {
        public string npcCode;
        public string npcName;
        public string dialogueCode;
        public string reply;
        public string replyTh;
        public string nodeId;
        public bool ended;
        public bool understood;
        public string quality;
        public string feedbackTh;
        public string hintTh;
        public string[] suggestions;
        public string source;
        public bool fallback;
        public int remainingToday;
        public LanguageQuest.Client.Achievements.AchievementEarnedData[] newAchievements;
    }

    /// <summary>GET /api/v1/ai/status.</summary>
    [Serializable]
    public sealed class AiStatusData
    {
        public string chatProvider;
        public string chatMode;
        public bool speechToTextAvailable;
        public bool textToSpeechAvailable;
        public int dailyChatLimit;
        public int maxMessageLength;
    }
}
