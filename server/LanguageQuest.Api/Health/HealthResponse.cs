namespace LanguageQuest.Api.Health;

/// <summary>JSON body returned by the health endpoints (camelCase on the wire).</summary>
public sealed record HealthResponse(
    string Status,
    double TotalDurationMs,
    DateTimeOffset CheckedAtUtc,
    IReadOnlyList<HealthCheckEntry> Checks);

public sealed record HealthCheckEntry(
    string Name,
    string Status,
    double DurationMs,
    string? Description);
