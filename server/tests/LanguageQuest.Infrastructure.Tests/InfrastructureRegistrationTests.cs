using LanguageQuest.Application.Abstractions.Persistence;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class InfrastructureRegistrationTests
{
    [Fact]
    public void Missing_connection_string_is_rejected_with_actionable_message()
    {
        using var provider = TestServices.Build(connectionString: null);

        var ex = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DatabaseOptions>>().Value);

        Assert.Contains("ConnectionStrings:LanguageQuest", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Services_resolve_when_connection_string_is_present()
    {
        using var provider = TestServices.Build("Server=localhost;Database=Any;TrustServerCertificate=True");
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IDatabaseConnectivity>());
    }

    [Fact]
    public async Task CanConnect_returns_false_instead_of_throwing_when_server_is_unreachable()
    {
        // Port 1 on loopback: nothing listens there, so the TCP connect is refused quickly.
        using var provider = TestServices.Build(
            "Server=tcp:127.0.0.1,1;Database=Any;User ID=x;Password=x;TrustServerCertificate=True;Connect Timeout=3");
        using var scope = provider.CreateScope();
        var connectivity = scope.ServiceProvider.GetRequiredService<IDatabaseConnectivity>();

        var canConnect = await connectivity.CanConnectAsync(TestContext.Current.CancellationToken);

        Assert.False(canConnect);
    }
}
