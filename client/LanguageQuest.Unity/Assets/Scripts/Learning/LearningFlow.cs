// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;
using System.Globalization;
using System.Text;

namespace LanguageQuest.Client.Learning
{
    /// <summary>Engine-independent texts for the review and progress screens (tested under .NET in CI).</summary>
    public static class LearningFlow
    {
        public const int BarLength = 20;

        public static string SkillNameTh(string skill)
        {
            switch (skill)
            {
                case "Listening": return "การฟัง";
                case "Speaking": return "การพูด";
                case "Reading": return "การอ่าน";
                case "Writing": return "การเขียน";
                case "Vocabulary": return "คำศัพท์";
                case "Grammar": return "ไวยากรณ์";
                case "Pragmatics": return "ความเหมาะสมในการสื่อสาร";
                case "GrammarVocabulary": return "ไวยากรณ์และคำศัพท์"; // MVP1 servers
                default: return skill ?? "";
            }
        }

        public static string MistakeNameTh(string mistakeType)
        {
            switch (mistakeType)
            {
                case "Grammar": return "ไวยากรณ์";
                case "Vocabulary": return "คำศัพท์";
                case "Comprehension": return "ความเข้าใจ";
                case "Politeness": return "ความสุภาพ";
                default: return mistakeType ?? "";
            }
        }

        /// <summary>ASCII bar so it renders with any font: [#####---------------].</summary>
        public static string Bar(int score)
        {
            int filled = (int)Math.Round(Math.Max(0, Math.Min(100, score)) / 100.0 * BarLength, MidpointRounding.AwayFromZero);
            return "[" + new string('#', filled) + new string('-', BarLength - filled) + "]";
        }

        public const string BarFilledColor = "#7CD992";
        public const string BarEmptyColor = "#5A6472";

        /// <summary>
        /// Bar for the UI: filled and empty cells use the SAME glyph ('#') in two colours (rich text),
        /// so every bar has exactly the same width even with a proportional font ('#' and '-' differ in width).
        /// </summary>
        public static string ColoredBar(int score)
        {
            int filled = (int)Math.Round(Math.Max(0, Math.Min(100, score)) / 100.0 * BarLength, MidpointRounding.AwayFromZero);
            var sb = new StringBuilder("[");
            if (filled > 0) sb.Append("<color=").Append(BarFilledColor).Append('>').Append('#', filled).Append("</color>");
            if (filled < BarLength) sb.Append("<color=").Append(BarEmptyColor).Append('>').Append('#', BarLength - filled).Append("</color>");
            return sb.Append(']').ToString();
        }

        public static string SkillLine(SkillProgressData skill)
        {
            if (skill == null) return string.Empty;
            // Bar first, drawn with one glyph in two colours (ColoredBar), so the bars line up
            // even with a proportional font and Thai skill names of different widths.
            string name = SkillNameTh(skill.skill);
            return skill.attempts == 0
                ? ColoredBar(0) + "    -    " + name + "  (ยังไม่มีข้อมูล)"
                : ColoredBar(skill.score) + "  " + skill.score.ToString().PadLeft(3) + "  " + name + "  (" + skill.attempts + " ครั้ง)";
        }

        public static string SkillsText(LearningProgressData progress)
        {
            var sb = new StringBuilder();
            if (progress?.skills == null) return string.Empty;
            foreach (var skill in progress.skills)
            {
                if (skill == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(SkillLine(skill));
            }
            return sb.ToString();
        }

        public static string SummaryText(LearningProgressData progress, RecommendationData[] recommendations)
        {
            var sb = new StringBuilder();
            var v = progress?.vocabulary;
            if (v != null) sb.Append("คำศัพท์: เรียนแล้ว ").Append(v.learned).Append(" · จำได้แม่น ").Append(v.mastered).Append(" · ถึงเวลาทบทวน ").Append(v.due);

            if (progress?.recentMistakes != null)
            {
                var mistakes = new StringBuilder();
                foreach (var m in progress.recentMistakes)
                {
                    if (m == null || m.count <= 0) continue;
                    if (mistakes.Length > 0) mistakes.Append(", ");
                    mistakes.Append(MistakeNameTh(m.mistakeType)).Append(' ').Append(m.count);
                }
                sb.Append("\nข้อผิดพลาด 30 วันล่าสุด: ").Append(mistakes.Length > 0 ? mistakes.ToString() : "ไม่มี");
            }

            if (recommendations != null && recommendations.Length > 0)
            {
                sb.Append("\nแนะนำ:");
                foreach (var r in recommendations)
                {
                    if (r == null) continue;
                    sb.Append("\n• ");
                    if (r.kind == "Quest") sb.Append(r.title).Append(" (").Append(r.questCode).Append(") — ");
                    sb.Append(r.reasonTh);
                }
            }
            return sb.ToString();
        }

        /// <summary>Formats an ISO UTC time from the API in the player's local time zone, e.g. "12/12 18:30".</summary>
        public static string LocalTime(string isoUtc, TimeZoneInfo zone = null)
        {
            if (string.IsNullOrEmpty(isoUtc)) return string.Empty;
            if (!DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
            {
                return string.Empty;
            }
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone ?? TimeZoneInfo.Local);
            return local.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
        }

        public static string ReviewFeedback(ReviewResultData result)
        {
            if (result == null) return string.Empty;
            var sb = new StringBuilder();
            sb.Append(result.word).Append(" = ").Append(result.meaningTh);
            if (!string.IsNullOrEmpty(result.exampleSentence)) sb.Append("\nตัวอย่าง: \"").Append(result.exampleSentence).Append('"');
            sb.Append("\nความแม่นยำ ").Append(result.masteryScore).Append("% · ทบทวนอีกครั้ง ").Append(LocalTime(result.nextReviewAt));
            var earned = LanguageQuest.Client.Achievements.AchievementFlow.EarnedText(result.newAchievements);
            if (earned != null) sb.Append('\n').Append(earned);
            return sb.ToString();
        }
    }
}
