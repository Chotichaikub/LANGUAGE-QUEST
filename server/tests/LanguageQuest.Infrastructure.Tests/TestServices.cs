using LanguageQuest.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Infrastructure.Tests;

internal static class TestServices
{
    /// <summary>Test-only key (>= 32 bytes). Never used outside tests.</summary>
    public const string TestSigningKey = "test-only-signing-key-0123456789-abcdefghijklmnop";

    public static ServiceProvider Build(string? connectionString, IDictionary<string, string?>? overrides = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:LanguageQuest"] = connectionString,
                ["Jwt:SigningKey"] = TestSigningKey,
            })
            .AddInMemoryCollection(overrides ?? new Dictionary<string, string?>())
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });
    }
}
