namespace LanguageQuest.Application.Abstractions.Persistence;

/// <summary>
/// Answers "can the application reach its database right now?".
/// Implemented in Infrastructure; consumed by the API readiness check so the
/// API layer never depends on EF Core directly.
/// </summary>
public interface IDatabaseConnectivity
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
