namespace LanguageQuest.Infrastructure.Persistence.Configurations;

internal static class ConfigurationHelpers
{
    /// <summary>Max length of enum columns stored as their names.</summary>
    public const int EnumMaxLength = 20;

    /// <summary>SQL for a CHECK constraint that only allows the names of <typeparamref name="TEnum"/>.</summary>
    public static string EnumCheck<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"[{column}] IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"N'{n}'"))})";
}
