// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System.Text;

namespace LanguageQuest.Client.Quest
{
    public enum QuestEntry
    {
        /// <summary>Quest can be started: offer it.</summary>
        Offer,

        /// <summary>Quest was started before: offer to continue at the current step.</summary>
        Resume,

        /// <summary>Done already: the NPC conversation is practice only.</summary>
        AlreadyCompleted,

        /// <summary>Player level too low.</summary>
        Locked,

        /// <summary>Anything else (no steps, unknown status).</summary>
        Unavailable,
    }

    /// <summary>Engine-independent quest-flow decisions and texts (tested under .NET in CI).</summary>
    public static class QuestFlow
    {
        public const string Dialogue = "Dialogue";
        public const string Vocabulary = "Vocabulary";
        public const string MultipleChoice = "MultipleChoice";
        public const string Speaking = "Speaking";
        public const string Writing = "Writing";

        public static int StepCount(QuestDetailData quest) => quest?.steps == null ? 0 : quest.steps.Length;

        public static QuestEntry Entry(QuestDetailData quest)
        {
            if (quest == null || StepCount(quest) == 0) return QuestEntry.Unavailable;
            switch (quest.status)
            {
                case "Available": return QuestEntry.Offer;
                case "InProgress": return QuestEntry.Resume;
                case "Completed": return QuestEntry.AlreadyCompleted;
                case "Locked": return QuestEntry.Locked;
                default: return QuestEntry.Unavailable;
            }
        }

        /// <summary>The step with this order, or null (e.g. all steps passed).</summary>
        public static QuestStepData Step(QuestDetailData quest, int stepOrder)
        {
            if (quest?.steps == null) return null;
            foreach (var step in quest.steps)
            {
                if (step != null && step.stepOrder == stepOrder) return step;
            }
            return null;
        }

        public static bool IsSupported(QuestStepData step)
        {
            if (step == null) return false;
            switch (step.stepType)
            {
                case Dialogue:
                case Vocabulary:
                case MultipleChoice:
                case Writing:
                    return true;
                case Speaking:
                    return step.allowTextFallback; // voice input arrives in Phase 7
                default:
                    return false;
            }
        }

        public static string StepLabel(QuestDetailData quest, int stepOrder) =>
            "ขั้นที่ " + stepOrder + "/" + StepCount(quest);

        public static string RewardText(int exp, int coins) => "รางวัล " + exp + " EXP · " + coins + " Coins";

        public static string VocabularyText(QuestStepData step)
        {
            var sb = new StringBuilder();
            if (step?.words == null) return string.Empty;
            foreach (var w in step.words)
            {
                if (w == null || string.IsNullOrEmpty(w.word)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("• ").Append(w.word);
                if (!string.IsNullOrEmpty(w.meaningTh)) sb.Append("  —  ").Append(w.meaningTh);
                if (!string.IsNullOrEmpty(w.example)) sb.Append("\n     \"").Append(w.example).Append('"');
            }
            return sb.ToString();
        }

        public static string ResultText(QuestCompletionData result)
        {
            if (result == null) return string.Empty;
            var sb = new StringBuilder();
            sb.Append("คะแนน ").Append(result.score).Append("/100   +").Append(result.rewardExp)
              .Append(" EXP   +").Append(result.rewardCoins).Append(" Coins");
            if (result.alreadyCompleted) sb.Append("\n(เควสต์นี้รับรางวัลไปแล้ว ไม่ได้รับซ้ำ)");
            if (result.leveledUp && result.player != null) sb.Append("\nเลเวลอัป! ตอนนี้ Level ").Append(result.player.playerLevel);
            var earned = LanguageQuest.Client.Achievements.AchievementFlow.EarnedText(result.newAchievements);
            if (earned != null) sb.Append('\n').Append(earned);
            return sb.ToString();
        }

        public static string StatsText(int level, long exp, long expForNextLevel, long coins) =>
            "Lv " + level + "   EXP " + exp + "/" + expForNextLevel + "   Coins " + coins;
    }
}
