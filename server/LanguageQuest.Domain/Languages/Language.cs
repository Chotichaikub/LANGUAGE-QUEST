namespace LanguageQuest.Domain.Languages;

/// <summary>
/// A language the game can teach. MVP: English active; Japanese/Korean exist as inactive rows so the
/// data model already supports them (handoff §1 MVP Non-Goals).
/// </summary>
public sealed class Language
{
    public const int CodeMaxLength = 10;
    public const int NameMaxLength = 50;

    /// <summary>Well-known code of the MVP language.</summary>
    public const string English = "en";

    private Language()
    {
    }

    public int LanguageId { get; private set; }

    /// <summary>IETF/ISO 639-1 style code, e.g. "en", "ja", "ko". Unique.</summary>
    public string LanguageCode { get; private set; } = string.Empty;

    public string LanguageName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }
}
