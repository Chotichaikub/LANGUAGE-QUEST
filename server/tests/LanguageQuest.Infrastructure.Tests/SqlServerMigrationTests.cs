using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Application.Players;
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

            // Phase 2 seed data arrives with the migrations.
            Assert.Equal(3, await db.Languages.CountAsync(ct));
            Assert.Equal(4, await db.Zones.CountAsync(ct));
            Assert.Equal(7, await db.Locations.CountAsync(ct));
            Assert.Equal(10, await db.Quests.CountAsync(ct));
            Assert.Equal(4, await db.QuestSteps.CountAsync(q => q.QuestId == 5, ct));

            // Phase 4: NPCs and guided dialogues (ISJSON check passed on insert).
            Assert.Equal(2, await db.Npcs.CountAsync(ct));
            Assert.Equal(2, await db.Dialogues.CountAsync(ct));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Register_login_and_queries_work_against_sql_server()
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
        using (var setup = provider.CreateScope())
        {
            await setup.ServiceProvider.GetRequiredService<LanguageQuestDbContext>().Database.MigrateAsync(ct);
        }

        try
        {
            using var scope = provider.CreateScope();
            var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();

            var registered = await auth.RegisterAsync(new RegisterRequest("sql@example.com", "Passw0rd!", "Sql Tester"), ct);
            Assert.True(registered.IsSuccess, registered.Error?.Message);

            var duplicate = await auth.RegisterAsync(new RegisterRequest("SQL@example.com", "Passw0rd!", "Again"), ct);
            Assert.Equal(ErrorType.Conflict, duplicate.Error?.Type);

            var login = await auth.LoginAsync(new LoginRequest("sql@example.com", "Passw0rd!"), ct);
            Assert.True(login.IsSuccess);
            Assert.Equal(registered.Value!.PlayerId, login.Value!.PlayerId);

            var profile = await scope.ServiceProvider.GetRequiredService<IPlayerQueries>()
                .GetByUserIdAsync(registered.Value.UserId, ct);
            Assert.Equal("A1", Assert.Single(profile!.Languages).CurrentLevel);

            var quests = await scope.ServiceProvider.GetRequiredService<ICatalogQueries>()
                .GetQuestsForUserAsync(registered.Value.UserId, new QuestFilter(null, "CITY", null), ct);
            Assert.True(quests.IsSuccess);
            Assert.Equal(new[] { "CITY-001", "CITY-002", "CITY-003" }, quests.Value!.Select(q => q.QuestCode));

            var dialogues = scope.ServiceProvider.GetRequiredService<IDialogueQueries>();
            var npcs = await dialogues.GetNpcsAsync(new NpcFilter("CITY_COFFEE_SHOP", null), ct);
            Assert.Equal("DLG-CITY-001-ORDER", Assert.Single(npcs.Value!).DefaultDialogueCode);
            var order = await dialogues.GetDialogueAsync("DLG-CITY-001-ORDER", ct);
            Assert.True(order.IsSuccess, order.Error?.Message);
            Assert.Equal("CITY-001", order.Value!.QuestCode);
            Assert.Equal(5, order.Value.Nodes.Count);
        }
        finally
        {
            using var cleanup = provider.CreateScope();
            await cleanup.ServiceProvider.GetRequiredService<LanguageQuestDbContext>()
                .Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
