// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Dialogue
{
    // Mirrors the API DTOs (LanguageQuest.Application.Dialogues). Field names match the camelCase JSON
    // because JsonUtility maps public fields by exact name. Engine-independent (tested under .NET in CI).

    [Serializable]
    public sealed class NpcData
    {
        public string npcCode;
        public string displayName;
        public string role;
        public string locationCode;
        public string defaultDialogueCode;
    }

    /// <summary>GET /api/v1/npcs returns an array; ApiJson.WrapArray turns it into {"items": [...]}.</summary>
    [Serializable]
    public sealed class NpcListData
    {
        public NpcData[] items;
    }

    [Serializable]
    public sealed class DialogueData
    {
        public string dialogueCode;
        public string title;
        public string npcCode;
        public string npcName;
        public string languageCode;
        public string levelCode;
        public string mode;
        public string questCode;
        public string startNodeId;
        public DialogueNodeData[] nodes;
    }

    [Serializable]
    public sealed class DialogueNodeData
    {
        public string id;
        public string text;
        public string translationTh;
        public string hintTh;
        public string next;
        public bool end;
        public DialogueChoiceData[] choices;

        public bool HasChoices => choices != null && choices.Length > 0;
    }

    [Serializable]
    public sealed class DialogueChoiceData
    {
        public string id;
        public string text;
        public string translationTh;

        /// <summary>best | ok | poor (practice feedback; rewards are decided by the server).</summary>
        public string quality;
        public string feedbackTh;
        public string next;
    }
}
