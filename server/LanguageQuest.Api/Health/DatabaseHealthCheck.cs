using LanguageQuest.Application.Abstractions.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LanguageQuest.Api.Health;

/// <summary>Readiness check: is SQL Server reachable with the configured connection string?</summary>
internal sealed partial class DatabaseHealthCheck(
    IDatabaseConnectivity connectivity,
    ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await connectivity.CanConnectAsync(cancellationToken).ConfigureAwait(false)
                ? HealthCheckResult.Healthy("Database is reachable.")
                : new HealthCheckResult(context.Registration.FailureStatus, "Database is unreachable.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // timeout / request aborted: the health check service reports it
        }
        catch (Exception ex)
        {
            // Details go to the log only; the HTTP response never exposes exception text.
            LogCheckFailed(logger, ex);
            return new HealthCheckResult(context.Registration.FailureStatus, "Database check failed.");
        }
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "Database health check failed.")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
