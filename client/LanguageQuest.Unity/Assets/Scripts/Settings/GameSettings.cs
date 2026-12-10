// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

namespace LanguageQuest.Client.Settings
{
    /// <summary>Text sizes the player can pick (handoff §7: adjustable text size).</summary>
    public enum TextSize
    {
        Small = 0,
        Medium = 1,
        Large = 2,
        ExtraLarge = 3,
    }

    /// <summary>Player settings (Phase 8), engine-independent. Stored with PlayerPrefs by SettingsController.</summary>
    public sealed class GameSettings
    {
        public const string TextSizeKey = "lq.textSize";
        public const string TranslationKey = "lq.showTranslation";

        public TextSize TextSize = TextSize.Medium;
        public bool ShowTranslationByDefault = true;

        public static float Scale(TextSize size)
        {
            switch (size)
            {
                case TextSize.Small: return 0.85f;
                case TextSize.Large: return 1.2f;
                case TextSize.ExtraLarge: return 1.4f;
                default: return 1f;
            }
        }

        public static TextSize Next(TextSize size) => size == TextSize.ExtraLarge ? TextSize.Small : (TextSize)((int)size + 1);

        public static string NameTh(TextSize size)
        {
            switch (size)
            {
                case TextSize.Small: return "เล็ก";
                case TextSize.Large: return "ใหญ่";
                case TextSize.ExtraLarge: return "ใหญ่มาก";
                default: return "กลาง";
            }
        }

        /// <summary>Reads a stored int safely (unknown values → Medium).</summary>
        public static TextSize FromStored(int value) =>
            value >= (int)TextSize.Small && value <= (int)TextSize.ExtraLarge ? (TextSize)value : TextSize.Medium;

        public string[] MenuChoices() => new[]
        {
            "ขนาดตัวอักษร: " + NameTh(TextSize) + "  (กดเพื่อเปลี่ยน)",
            "คำแปลไทยตอนเริ่มบทสนทนา: " + (ShowTranslationByDefault ? "เปิด" : "ปิด") + "  (กดเพื่อเปลี่ยน)",
        };
    }
}
