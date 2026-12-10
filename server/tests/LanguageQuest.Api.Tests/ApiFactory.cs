using System.Net.Http.Headers;
using System.Net.Http.Json;
using LanguageQuest.Application.Abstractions.Persistence;
using LanguageQuest.Application.Auth;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// Hosts the real API in memory. SQL Server is replaced by the EF Core in-memory provider
/// (one private database per factory, seeded from HasData) and the readiness check by
/// <see cref="FakeDatabaseConnectivity"/>, so these tests need no SQL Server.
/// Constraints that only SQL Server enforces (unique indexes, CHECKs) are covered by
/// the SQL Server tests in LanguageQuest.Infrastructure.Tests.
/// </summary>
public sealed class ApiFactory(Action<IWebHostBuilder>? configure = null) : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"lq-api-tests-{Guid.NewGuid():N}";

    public FakeDatabaseConnectivity Database { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // Development => temporary JWT signing key
        builder.UseSetting("ConnectionStrings:LanguageQuest", "Server=unused-in-tests;Database=unused");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", "1000");
        builder.UseSetting("Database:MigrateOnStartup", "false"); // in-memory provider: EnsureCreated below
        builder.UseSetting("Content:ImportOnStartup", "false"); // imported after EnsureCreated below
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDatabaseConnectivity>();
            services.AddSingleton<IDatabaseConnectivity>(Database);

            services.RemoveAll<DbContextOptions<LanguageQuestDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<LanguageQuestDbContext>>();
            services.AddDbContext<LanguageQuestDbContext>(o => o
                .UseInMemoryDatabase(_databaseName)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
        configure?.Invoke(builder); // per-test settings / fake providers (applied last)
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>().Database.EnsureCreated(); // applies seed data

        // MVP2: quests and steps come from the repository's content files, as in Development.
        var importer = scope.ServiceProvider.GetRequiredService<LanguageQuest.Infrastructure.Content.ContentImporter>();
        var report = importer.ImportAsync(LanguageQuest.Infrastructure.Content.ContentImporter.DefaultPath(AppContext.BaseDirectory), CancellationToken.None)
            .GetAwaiter().GetResult();
        if (!report.Succeeded) throw new InvalidOperationException("Content import failed: " + string.Join("; ", report.Errors));
        return host;
    }

    /// <summary>Registers a fresh account and returns a client that sends its bearer token.</summary>
    public async Task<(HttpClient Client, AuthResponse Auth)> CreateAuthenticatedClientAsync(
        string? email = null, CancellationToken cancellationToken = default)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(
            email ?? $"player-{Guid.NewGuid():N}@example.com", "Passw0rd!", "Test Player"), cancellationToken);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }
}

public sealed class FakeDatabaseConnectivity : IDatabaseConnectivity
{
    public Func<CancellationToken, Task<bool>> Behavior { get; set; } = _ => Task.FromResult(true);
    public int CallCount { get; private set; }

    public Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        CallCount++;
        return Behavior(cancellationToken);
    }
}
