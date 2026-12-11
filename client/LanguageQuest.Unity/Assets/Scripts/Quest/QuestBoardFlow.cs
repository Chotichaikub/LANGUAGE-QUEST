// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;
using System.Text;

namespace LanguageQuest.Client.Quest
{
    public enum BoardAction
    {
        /// <summary>Available: start it.</summary>
        Start,

        /// <summary>Started before: continue at the current step.</summary>
        Resume,

        /// <summary>Done: the reward was given once; it cannot be played for a reward again.</summary>
        Completed,

        /// <summary>Prerequisites or player level missing.</summary>
        Locked,

        /// <summary>M2.3: the last try was below the pass score; starting again begins a new try.</summary>
        Retry,

        /// <summary>Planned in the path, no steps yet.</summary>
        ComingSoon,
    }

    /// <summary>Quest Board (MVP2 M2.1, key Q) decisions and texts. Engine-independent (tested under .NET).</summary>
    public static class QuestBoardFlow
    {
        public const int PageSize = 6;
        public const string Back = "<< กลับ";
        public const string NextPage = "หน้าถัดไป >>";
        public const string PreviousPage = "<< หน้าก่อน";

        public static string LevelChoice(QuestPathLevelData level)
        {
            if (level == null) return string.Empty;
            int playable = 0;
            foreach (var q in level.quests ?? new QuestPathItemData[0]) if (q != null && q.playable) playable++;
            if (level.total == 0) return level.levelCode + "   (เร็วๆ นี้)";
            return level.levelCode + "   ผ่านแล้ว " + level.completed + "/" + level.total
                   + (playable < level.total ? "   · พร้อมเล่น " + playable + " เควสต์" : "");
        }

        public static string StatusLabel(QuestPathItemData item)
        {
            if (item == null) return string.Empty;
            if (!item.playable && item.status != "Completed") return "[เร็วๆ นี้]";
            switch (item.status)
            {
                case "Completed": return "[ผ่านแล้ว]";
                case "InProgress": return "[กำลังทำ]";
                case "Available": return "[พร้อม]";
                case "Locked": return "[ล็อก]";
                case "Failed": return "[ลองใหม่]";
                default: return "[" + item.status + "]";
            }
        }

        public static string ItemChoice(QuestPathItemData item)
        {
            if (item == null) return string.Empty;
            var sb = new StringBuilder();
            sb.Append(StatusLabel(item)).Append(' ').Append(item.title);
            if (item.isCheckpoint) sb.Append("  (ด่านทดสอบ)");
            if (item.playable && item.estimatedMinutes > 0) sb.Append("  · ").Append(item.estimatedMinutes).Append(" นาที");
            return sb.ToString();
        }

        /// <summary>Items of one page (0-based).</summary>
        public static QuestPathItemData[] Page(QuestPathItemData[] items, int page)
        {
            items = items ?? new QuestPathItemData[0];
            int start = Math.Max(0, page) * PageSize;
            if (start >= items.Length) return new QuestPathItemData[0];
            int count = Math.Min(PageSize, items.Length - start);
            var result = new QuestPathItemData[count];
            Array.Copy(items, start, result, 0, count);
            return result;
        }

        public static int PageCount(QuestPathItemData[] items) =>
            items == null || items.Length == 0 ? 1 : (items.Length + PageSize - 1) / PageSize;

        public static BoardAction Action(QuestDetailData quest)
        {
            if (quest == null || QuestFlow.StepCount(quest) == 0) return BoardAction.ComingSoon;
            switch (quest.status)
            {
                case "Available": return BoardAction.Start;
                case "InProgress": return BoardAction.Resume;
                case "Completed": return BoardAction.Completed;
                case "Failed": return BoardAction.Retry;
                default: return BoardAction.Locked;
            }
        }

        /// <summary>The detail screen text: scenario, objectives, skills, time, reward, and why it is locked.</summary>
        public static string DetailText(QuestDetailData quest)
        {
            if (quest == null) return string.Empty;
            var sb = new StringBuilder();
            if (quest.scenario != null && !string.IsNullOrEmpty(quest.scenario.context))
            {
                sb.Append("สถานการณ์: ").Append(quest.scenario.context);
                if (!string.IsNullOrEmpty(quest.scenario.npcRole)) sb.Append(" (คู่สนทนา: ").Append(quest.scenario.npcRole).Append(')');
                sb.Append('\n');
            }

            if (quest.objectives != null && quest.objectives.Length > 0)
            {
                sb.Append("เป้าหมาย:");
                foreach (var o in quest.objectives) if (!string.IsNullOrEmpty(o)) sb.Append("\n  • ").Append(o);
                sb.Append('\n');
            }

            if (quest.skills != null && quest.skills.Length > 0) sb.Append("ทักษะ: ").Append(string.Join(", ", quest.skills)).Append('\n');

            sb.Append("ระดับ ").Append(quest.levelCode);
            if (quest.estimatedMinutes > 0) sb.Append(" · ประมาณ ").Append(quest.estimatedMinutes).Append(" นาที");
            int steps = QuestFlow.StepCount(quest);
            if (steps > 0) sb.Append(" · ").Append(steps).Append(" ขั้น");
            if (quest.passScore > 0) sb.Append(" · ผ่านที่ ").Append(quest.passScore).Append(" คะแนน");
            sb.Append('\n').Append(QuestFlow.RewardText(quest.rewardExp, quest.rewardCoins));

            switch (Action(quest))
            {
                case BoardAction.Locked:
                    sb.Append('\n').Append(quest.missingPrerequisites != null && quest.missingPrerequisites.Length > 0
                        ? "ล็อกอยู่: ต้องผ่าน " + string.Join(", ", quest.missingPrerequisites) + " ก่อน"
                        : "ล็อกอยู่: เลเวลยังไม่ถึง");
                    break;
                case BoardAction.Resume:
                    sb.Append("\nทำต่อจาก").Append(QuestFlow.StepLabel(quest, quest.currentStepOrder));
                    break;
                case BoardAction.Retry:
                    sb.Append("\nครั้งที่แล้วยังไม่ผ่าน (ต้องได้ ").Append(quest.passScore).Append(" คะแนน) เริ่มใหม่ได้ตั้งแต่ขั้นแรก");
                    break;
                case BoardAction.Completed:
                    sb.Append("\nผ่านเควสต์นี้แล้ว (รับรางวัลไปแล้ว)");
                    break;
                case BoardAction.ComingSoon:
                    sb.Append("\nเนื้อหาเควสต์นี้กำลังจัดทำ (เร็วๆ นี้)");
                    break;
            }

            return sb.ToString();
        }

        /// <summary>Choices on the detail screen; the first one plays the quest when <see cref="CanPlay"/>.</summary>
        public static string[] DetailChoices(QuestDetailData quest)
        {
            switch (Action(quest))
            {
                case BoardAction.Start: return new[] { "เริ่มเควสต์", Back };
                case BoardAction.Resume: return new[] { "ทำเควสต์ต่อ", Back };
                case BoardAction.Retry: return new[] { "เริ่มใหม่อีกครั้ง", Back };
                default: return new[] { Back };
            }
        }

        public static bool CanPlay(QuestDetailData quest)
        {
            var action = Action(quest);
            return action == BoardAction.Start || action == BoardAction.Resume || action == BoardAction.Retry;
        }
    }
}
