// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System.Text;

namespace LanguageQuest.Client.Achievements
{
    /// <summary>Engine-independent texts for achievements and the dashboard (Phase 8).</summary>
    public static class AchievementFlow
    {
        /// <summary>"ปลดล็อกความสำเร็จ: เควสต์แรก (+20 EXP) · ..." or null when nothing was earned.</summary>
        public static string EarnedText(AchievementEarnedData[] earned)
        {
            if (earned == null || earned.Length == 0) return null;
            var sb = new StringBuilder("ปลดล็อกความสำเร็จ: ");
            bool first = true;
            foreach (var a in earned)
            {
                if (a == null) continue;
                if (!first) sb.Append(" · ");
                first = false;
                sb.Append(string.IsNullOrEmpty(a.nameTh) ? a.name : a.nameTh);
                if (a.rewardExp > 0) sb.Append(" (+").Append(a.rewardExp).Append(" EXP)");
            }
            return first ? null : sb.ToString();
        }

        /// <summary>One line per achievement: "[สำเร็จ] ..." or "[2/10] ...".</summary>
        public static string ListText(AchievementData[] items)
        {
            if (items == null || items.Length == 0) return "ยังไม่มีความสำเร็จ";
            var sb = new StringBuilder();
            foreach (var a in items)
            {
                if (a == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(a.earned ? "[สำเร็จ] " : "[" + a.current + "/" + a.target + "] ");
                sb.Append(a.nameTh);
                if (a.rewardExp > 0) sb.Append(" (+").Append(a.rewardExp).Append(" EXP)");
                if (!string.IsNullOrEmpty(a.descriptionTh)) sb.Append(" — ").Append(a.descriptionTh);
            }
            return sb.ToString();
        }

        public static int EarnedCount(AchievementData[] items)
        {
            int n = 0;
            if (items != null) foreach (var a in items) if (a != null && a.earned) n++;
            return n;
        }

        /// <summary>Two-line summary at the top of the progress screen.</summary>
        public static string DashboardText(DashboardData d)
        {
            if (d == null) return null;
            var sb = new StringBuilder();
            if (d.player != null)
            {
                sb.Append("Lv ").Append(d.player.playerLevel).Append(" · EXP ").Append(d.player.totalExp).Append('/').Append(d.player.expForNextLevel)
                  .Append(" · Coins ").Append(d.player.coins).Append(" · ");
            }
            sb.Append("ความสำเร็จ ").Append(d.achievementsEarned).Append('/').Append(d.achievementsTotal);
            sb.Append("\nเควสต์สำเร็จ ").Append(d.questsCompleted).Append('/').Append(d.questsAvailable)
              .Append(" · คำศัพท์ ").Append(d.wordsLearned).Append(" (แม่น ").Append(d.wordsMastered).Append(')')
              .Append(" · ทบทวน ").Append(d.reviewsAnswered).Append(" ครั้ง · คุยอิสระจบ ").Append(d.freeTalksCompleted).Append(" ครั้ง");
            return sb.ToString();
        }
    }
}
