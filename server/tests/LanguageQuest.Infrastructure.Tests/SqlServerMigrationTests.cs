using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Common;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;
using LanguageQuest.Infrastructure.Content;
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
            Assert.Equal(8, await db.Zones.CountAsync(ct)); // M2.2: TRAVEL, M2.4: CAREER, BUSINESS, world: COMMUNITY
            Assert.Equal(19, await db.Locations.CountAsync(ct)); // world: library, clinic, bank, post office // M2.2: restaurant, airport, hotel, tour desk; M2.4: career + business offices
            Assert.Equal(10, await db.Quests.CountAsync(ct)); // MVP1 rows from InitialCreate (QuestEngineV2 keeps them)

            // MVP2 M2.1: content/ is imported on top: codes renamed via legacyCode, steps and prerequisites synced.
            var importer = scope.ServiceProvider.GetRequiredService<ContentImporter>();
            var root = ContentImporter.DefaultPath(AppContext.BaseDirectory);
            var first = await importer.ImportAsync(root, ct);
            Assert.True(first.Succeeded, string.Join("; ", first.Errors));
            Assert.Equal((62, 52), (first.Files, first.Created)); // 10 MVP1 rows updated in place, 52 new
            Assert.Equal(62, await db.Quests.CountAsync(ct));
            Assert.Equal("A1-CITY-001", (await db.Quests.SingleAsync(q => q.QuestId == 5, ct)).QuestCode);
            Assert.Equal("CITY-001", (await db.Quests.SingleAsync(q => q.QuestId == 5, ct)).LegacyCode);
            Assert.Equal(5, await db.QuestSteps.CountAsync(q => q.QuestId == 5, ct)); // + the closing role-play
            Assert.Equal(6, await db.QuestSteps.CountAsync(q => q.QuestId == 1, ct));
            Assert.Equal(80, await db.QuestPrerequisites.CountAsync(ct));
            Assert.Equal(37, await db.Npcs.CountAsync(ct));
            Assert.Equal(61, await db.Dialogues.CountAsync(ct));
            Assert.True(await db.VocabularyEntries.CountAsync(ct) > 100);
            var again = await importer.ImportAsync(root, ct);
            Assert.Equal((0, 0, 62), (again.Created, again.Updated, again.Unchanged)); // idempotent by content hash
            var m21Indexes = await db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE is_unique = 1 AND name IN ('IX_Quests_LegacyCode', 'IX_QuestSteps_QuestId_StepKey', 'IX_PlayerQuestSteps_PlayerQuestId_StepOrder')")
                .SingleAsync(ct);
            Assert.Equal(3, m21Indexes);

            // Phase 4: NPCs and guided dialogues (ISJSON check passed on insert).
            Assert.Equal(37, await db.Npcs.CountAsync(ct)); // 2 seeded + 35 from content
            Assert.Equal(61, await db.Dialogues.CountAsync(ct)); // 2 seeded + 59 from content

            // Phase 6: vocabulary bank.
            Assert.True(await db.VocabularyEntries.CountAsync(ct) > 100); // 12 seeded + words of quest vocabulary steps

            // Phase 8: achievements master data.
            Assert.Equal(6, await db.Achievements.CountAsync(ct));

            // Phase 7: one AI usage row per player per day.
            Assert.Equal(0, await db.AiUsages.CountAsync(ct));
            Assert.Equal(0, await db.AiConversations.CountAsync(ct)); // M2.5: role-play conversations table
            var uniqueIndexes = await db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE name = 'IX_AiUsage_PlayerId_UsageDate' AND is_unique = 1")
                .SingleAsync(ct);
            Assert.Equal(1, uniqueIndexes);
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
            var import = await setup.ServiceProvider.GetRequiredService<ContentImporter>()
                .ImportAsync(ContentImporter.DefaultPath(AppContext.BaseDirectory), ct);
            Assert.True(import.Succeeded, string.Join("; ", import.Errors));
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
            Assert.Equal(new[] { "A1-CITY-001", "A1-CITY-002", "A1-CITY-003", "A1-CITY-004", "A2-CITY-001", "A2-CITY-002", "A2-CITY-003", "B1-CITY-001" }, quests.Value!.Select(q => q.QuestCode)); // content sortOrder: A1, A2, then B1

            var dialogues = scope.ServiceProvider.GetRequiredService<IDialogueQueries>();
            var npcs = await dialogues.GetNpcsAsync(new NpcFilter("CITY_COFFEE_SHOP", null), ct);
            Assert.Equal("DLG-CITY-001-ORDER", Assert.Single(npcs.Value!).DefaultDialogueCode);
            var order = await dialogues.GetDialogueAsync("DLG-CITY-001-ORDER", ct);
            Assert.True(order.IsSuccess, order.Error?.Message);
            Assert.Equal("A1-CITY-001", order.Value!.QuestCode);
            Assert.Equal(5, order.Value.Nodes.Count);
        }
        finally
        {
            using var cleanup = provider.CreateScope();
            await cleanup.ServiceProvider.GetRequiredService<LanguageQuestDbContext>()
                .Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Parallel_completions_grant_the_reward_exactly_once()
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
            var import = await setup.ServiceProvider.GetRequiredService<ContentImporter>()
                .ImportAsync(ContentImporter.DefaultPath(AppContext.BaseDirectory), ct);
            Assert.True(import.Succeeded, string.Join("; ", import.Errors));
        }

        try
        {
            Guid userId;
            using (var scope = provider.CreateScope())
            {
                var registered = await scope.ServiceProvider.GetRequiredService<IAuthService>()
                    .RegisterAsync(new RegisterRequest("race@example.com", "Passw0rd!", "Racer"), ct);
                userId = registered.Value!.UserId;

                var quests = scope.ServiceProvider.GetRequiredService<IQuestService>();
                Assert.True((await quests.StartAsync(userId, "A1-CITY-001", ct)).IsSuccess);
                Assert.True((await quests.SubmitStepAsync(userId, "A1-CITY-001", 1, new SubmitStepRequest(true, null, null), ct)).Value!.Passed);
                Assert.True((await quests.SubmitStepAsync(userId, "A1-CITY-001", 2, new SubmitStepRequest(true, null, null), ct)).Value!.Passed);
                Assert.True((await quests.SubmitStepAsync(userId, "A1-CITY-001", 3, new SubmitStepRequest(null, "b", null), ct)).Value!.Passed);
                Assert.True((await quests.SubmitStepAsync(userId, "A1-CITY-001", 4,
                    new SubmitStepRequest(null, null, "Can I have a large coffee to go, please?"), ct)).Value!.Passed);

                // Step 5: the closing role-play with Mia (rubric only, no AI provider needed).
                var rolePlay = scope.ServiceProvider.GetRequiredService<LanguageQuest.Application.Ai.IRolePlayService>();
                var started = await rolePlay.StartAsync(userId, new LanguageQuest.Application.Ai.StartConversationRequest("A1-CITY-001", null), ct);
                Assert.True(started.IsSuccess, started.Error?.Code);
                foreach (var line in new[] { "Can I have a latte, please?", "Large, please." })
                {
                    var sent = await rolePlay.SendAsync(userId, started.Value!.ConversationId, new LanguageQuest.Application.Ai.ConversationMessageRequest(line, null), ct);
                    Assert.True(sent.IsSuccess, sent.Error?.Code);
                }
                Assert.True((await quests.SubmitStepAsync(userId, "A1-CITY-001", 5,
                    new SubmitStepRequest(null, null, null, ConversationId: started.Value!.ConversationId), ct)).Value!.Passed);
            }

            // Five "complete" requests at the same time (double click, network retry...): one reward only.
            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
            {
                using var scope = provider.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<IQuestService>().CompleteAsync(userId, "A1-CITY-001", ct);
            }));

            Assert.All(results, r => Assert.True(r.IsSuccess, r.Error?.Code));
            Assert.Single(results, r => !r.Value!.AlreadyCompleted);
            Assert.All(results, r => Assert.Equal(100, r.Value!.Score));

            using var check = provider.CreateScope();
            var db = check.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            Assert.Equal(1, await db.RewardTransactions.CountAsync(ct));
            var player = await db.Players.SingleAsync(p => p.UserId == userId, ct);
            Assert.Equal(80, player.TotalExp); // 50 quest + FIRST_QUEST 20 + WORDS_5 10 (Phase 8), each once
            Assert.Equal(10, player.Coins);
            Assert.Equal(2, await db.PlayerAchievements.CountAsync(ct));

            // Phase 8: five achievement evaluations at once (screens opened together): still each reward once.
            var lists = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
            {
                using var scope = provider.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<IAchievementService>().GetAsync(userId, ct);
            }));
            Assert.All(lists, l => Assert.True(l.IsSuccess));
            using var recheck = provider.CreateScope();
            var db2 = recheck.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            Assert.Equal(2, await db2.PlayerAchievements.CountAsync(ct));
            Assert.Equal(80, (await db2.Players.SingleAsync(p => p.UserId == userId, ct)).TotalExp);

            // M2.5: a role-play conversation row passes the SQL constraints, and MessageCount guards concurrent messages.
            var playerQuest = await db2.PlayerQuests.SingleAsync(pq => pq.PlayerId == player.PlayerId, ct);
            var conversation = LanguageQuest.Domain.Ai.AiConversation.Start(player.PlayerId, playerQuest.PlayerQuestId, playerQuest.QuestId, 4, "guided", 2, DateTime.UtcNow);
            db2.AiConversations.Add(conversation);
            await db2.SaveChangesAsync(ct);
            using var a = provider.CreateScope();
            using var b = provider.CreateScope();
            var dbA = a.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            var dbB = b.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            var first = await dbA.AiConversations.SingleAsync(c => c.AiConversationId == conversation.AiConversationId, ct);
            var second = await dbB.AiConversations.SingleAsync(c => c.AiConversationId == conversation.AiConversationId, ct);
            first.CountMessage(DateTime.UtcNow);
            first.NextTurn("[{\"Passed\":true,\"FirstScore\":100,\"Dimensions\":{}}]", DateTime.UtcNow);
            await dbA.SaveChangesAsync(ct);
            second.CountMessage(DateTime.UtcNow);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(ct));

            // M2.7 privacy: deleting the account removes every row of the player on SQL Server too.
            using (var del = provider.CreateScope())
            {
                var deleted = await del.ServiceProvider.GetRequiredService<IAuthService>().DeleteAccountAsync(userId, new DeleteAccountRequest("Passw0rd!"), ct);
                Assert.True(deleted.IsSuccess, deleted.Error?.Code);
            }

            using var after = provider.CreateScope();
            var dbC = after.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
            Assert.False(await dbC.Players.AnyAsync(p => p.UserId == userId, ct));
            Assert.Equal(0, await dbC.PlayerQuests.CountAsync(ct));
            Assert.Equal(0, await dbC.RewardTransactions.CountAsync(ct));
            Assert.Equal(0, await dbC.PlayerAchievements.CountAsync(ct));
            Assert.Equal(0, await dbC.AiConversations.CountAsync(ct));
            Assert.Equal(0, await dbC.PlayerQuestSteps.CountAsync(ct));
        }
        finally
        {
            using var cleanup = provider.CreateScope();
            await cleanup.ServiceProvider.GetRequiredService<LanguageQuestDbContext>()
                .Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
