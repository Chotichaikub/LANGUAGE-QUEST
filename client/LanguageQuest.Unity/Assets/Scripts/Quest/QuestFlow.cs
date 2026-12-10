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
        public const string Listening = "Listening";
        public const string MatchVocabulary = "MatchVocabulary";
        public const string ArrangeSentence = "ArrangeSentence";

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
                case Listening:
                    return !string.IsNullOrEmpty(step.transcript); // audio comes later: the transcript is shown
                case MatchVocabulary:
                    return step.matchLeft != null && step.matchLeft.Length > 0 && step.matchRight != null && step.matchRight.Length == step.matchLeft.Length;
                case ArrangeSentence:
                    return step.tiles != null && step.tiles.Length > 0;
                case Speaking:
                    return step.allowTextFallback; // voice input arrives in Phase 7
                default:
                    return false;
            }
        }

        /// <summary>Steps that only teach (pass on completion): no right/wrong feedback screen.</summary>
        public static bool IsLearningStep(QuestStepData step) =>
            step != null && (step.stepType == Dialogue || step.stepType == Vocabulary);

        public static string DimensionName(string name)
        {
            switch (name)
            {
                case "taskCompletion": return "ทำภารกิจ";
                case "meaning": return "ความหมาย";
                case "vocabulary": return "คำศัพท์";
                case "grammar": return "ไวยากรณ์";
                case "pragmatics": return "ความเหมาะสม";
                case "listening": return "การฟัง";
                case "reading": return "การอ่าน";
                default: return name;
            }
        }

        /// <summary>"คะแนน 75 · ความหมาย 100 · ไวยากรณ์ 50" (MVP2 step scores), or null when there is no score.</summary>
        public static string ScoreText(StepResultData result)
        {
            if (result == null || (result.score == 0 && (result.dimensions == null || result.dimensions.Length == 0))) return null;
            var sb = new StringBuilder("คะแนน ").Append(result.score);
            if (result.dimensions != null)
            {
                foreach (var d in result.dimensions)
                {
                    if (d == null || string.IsNullOrEmpty(d.name)) continue;
                    sb.Append(" · ").Append(DimensionName(d.name)).Append(' ').Append(d.score);
                }
            }
            return sb.ToString();
        }

        /// <summary>Listening without audio yet: what Sam says, shown as text.</summary>
        public static string ListeningText(QuestStepData step) =>
            step == null || string.IsNullOrEmpty(step.transcript) ? string.Empty : "ฟัง (ข้อความแทนเสียง): \"" + step.transcript + "\"";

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
