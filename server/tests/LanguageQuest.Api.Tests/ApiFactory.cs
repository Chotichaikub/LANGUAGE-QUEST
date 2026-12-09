using LanguageQuest.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LanguageQuest.Api.Tests;

/// <summary>
/// Hosts the real API in memory. SQL Server is replaced by <see cref="FakeDatabaseConnectivity"/>,
/// so these tests need no database.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeDatabaseConnectivity Database { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:LanguageQuest", "Server=unused-in-tests;Database=unused");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDatabaseConnectivity>();
            services.AddSingleton<IDatabaseConnectivity>(Database);
        });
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
