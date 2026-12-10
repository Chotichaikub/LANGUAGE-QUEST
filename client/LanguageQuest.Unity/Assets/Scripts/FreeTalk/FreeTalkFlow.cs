// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System.Text;

namespace LanguageQuest.Client.Ai
{
    /// <summary>Engine-independent texts and rules of the free-talk screen (Phase 7).</summary>
    public static class FreeTalkFlow
    {
        public const int DefaultMaxMessageLength = 200;

        /// <summary>Request for the NPC's greeting (no node yet).</summary>
        public static NpcChatRequestData StartRequest() =>
            new NpcChatRequestData { message = string.Empty, nodeId = string.Empty, dialogueCode = string.Empty };

        public static NpcChatRequestData AnswerRequest(NpcChatResponseData previous, string message) =>
            new NpcChatRequestData
            {
                message = (message ?? string.Empty).Trim(),
                nodeId = previous != null ? previous.nodeId ?? string.Empty : string.Empty,
                dialogueCode = previous != null ? previous.dialogueCode ?? string.Empty : string.Empty,
            };

        /// <summary>Feedback colour: best | ok | poor; "poor" when the NPC did not understand.</summary>
        public static string Quality(NpcChatResponseData r)
        {
            if (r == null) return null;
            if (!r.understood) return "poor";
            return string.IsNullOrEmpty(r.quality) ? "ok" : r.quality;
        }

        public static string FeedbackTitle(NpcChatResponseData r)
        {
            if (r == null) return null;
            if (!r.understood) return "NPC ยังไม่เข้าใจ ลองพูดใหม่";
            switch (r.quality)
            {
                case "best": return "ยอดเยี่ยม!";
                case "ok": return "เข้าใจได้";
                default: return "เข้าใจ แต่ยังไม่ค่อยเหมาะ";
            }
        }

        /// <summary>Hint shown under the reply: the Thai hint plus example replies.</summary>
        public static string HintText(NpcChatResponseData r)
        {
            if (r == null) return null;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(r.hintTh)) sb.Append(r.hintTh);
            if (r.suggestions != null && r.suggestions.Length > 0)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("ลองพูด เช่น: ");
                for (int i = 0; i < r.suggestions.Length; i++)
                {
                    if (i > 0) sb.Append("  /  ");
                    sb.Append('"').Append(r.suggestions[i]).Append('"');
                }
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        /// <summary>Line above the text box: what to do, the mode, and today's remaining messages.</summary>
        public static string Prompt(NpcChatResponseData r, AiStatusData status)
        {
            var sb = new StringBuilder("พิมพ์ภาษาอังกฤษตอบ ");
            sb.Append(r != null && !string.IsNullOrEmpty(r.npcName) ? r.npcName : "NPC");
            sb.Append(" แล้วกด Enter · ").Append(ModeText(status));
            if (r != null) sb.Append(" · วันนี้เหลือ ").Append(r.remainingToday).Append(" ข้อความ");
            return sb.ToString();
        }

        public static string ModeText(AiStatusData status)
        {
            if (status == null || status.chatMode != "ai") return "โหมดออฟไลน์ (NPC ตอบตามบท)";
            return "โหมด AI (" + status.chatProvider + ")";
        }

        /// <summary>Mic / listen buttons are shown only when the server says speech is available.</summary>
        public static bool ShowMicButton(AiStatusData status) => status != null && status.speechToTextAvailable;

        public static bool ShowListenButton(AiStatusData status) => status != null && status.textToSpeechAvailable;

        public static int MaxMessageLength(AiStatusData status) =>
            status != null && status.maxMessageLength > 0 ? status.maxMessageLength : DefaultMaxMessageLength;

        /// <summary>Thai message for a failed chat call.</summary>
        public static string ErrorText(long status, string code)
        {
            switch (code)
            {
                case "ai_daily_limit": return "วันนี้คุยอิสระครบโควตาแล้ว พรุ่งนี้มาคุยกันใหม่นะ";
                case "npc_not_found":
                case "dialogue_not_found": return "NPC นี้ยังไม่มีบทสำหรับคุยอิสระ";
                case "validation_failed": return "ข้อความยาวเกินไปหรือว่างเปล่า ลองพิมพ์ใหม่";
            }
            if (status == 429) return "ส่งข้อความเร็วเกินไป รอสักครู่แล้วลองใหม่";
            if (status == 401) return "เซสชันหมดอายุ กรุณาเข้าสู่ระบบใหม่";
            if (status == 0) return "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้ ตรวจสอบว่า API ทำงานอยู่";
            if (status == 503 || code == "service_unavailable") return "เซิร์ฟเวอร์ไม่พร้อมชั่วคราว ลองใหม่อีกครั้งในไม่กี่วินาที";
            if (status >= 500) return "เซิร์ฟเวอร์มีปัญหา กรุณาลองใหม่ภายหลัง";
            return "เกิดข้อผิดพลาด (" + status + ")";
        }
    }
}
