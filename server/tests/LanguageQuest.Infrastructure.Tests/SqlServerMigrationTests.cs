using LanguageQuest.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Infrastructure.Tests;

/// <summary>
/// Runs against a real SQL Server only when <c>LQ_TEST_SQLSERVER</c> is set, e.g.
/// <c>Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True</c>.
/// Creates a throw-away database, applies all migrations, then drops it.
/// </summary>
public sealed class SqlServerMigrationTests
{
    private const string EnvVar = "LQ_TEST_SQLSERVER";

    [Fact]
    public async Task Migrations_create_the_database_and_connectivity_reports_true()
    {
        var serverConnection = Environment.GetEnvironmentVariable(EnvVar);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(serverConnection),
            $"Set {EnvVar} to a SQL Server connection string to run this test.");

        var ct = TestContext.Current.CancellationToken;
        var csb = new SqlConnectionStringBuilder(serverConnection)
        {
            InitialCatalog = $"LanguageQuest_Test_{Guid.NewGuid():N}",
        };

        using var provider = TestServices.Build(csb.ConnectionString);
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();

        try
        {
            var defined = db.Database.GetMigrations().ToList();
            Assert.NotEmpty(defined); // Phase 1 requires the InitialCreate migration to exist.

            await db.Database.MigrateAsync(ct);

            var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
            Assert.Equal(defined, applied);
            Assert.True(await db.Database.CanConnectAsync(ct));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
