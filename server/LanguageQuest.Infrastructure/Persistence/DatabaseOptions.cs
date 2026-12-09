namespace LanguageQuest.Infrastructure.Persistence;

/// <summary>
/// Database settings. The connection string is read from
/// <c>ConnectionStrings:LanguageQuest</c> (User Secrets / environment variable
/// <c>ConnectionStrings__LanguageQuest</c>); the rest from the <c>Database</c> section.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public const string ConnectionStringName = "LanguageQuest";

    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>SQL command timeout in seconds.</summary>
    public int CommandTimeoutSeconds { get; set; } = 30;
}
