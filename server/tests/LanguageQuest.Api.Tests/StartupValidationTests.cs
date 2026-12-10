using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LanguageQuest.Api.Tests;

[Collection(nameof(HostStartupCollection))]
public sealed class StartupValidationTests
{
    [Fact]
    public void Api_fails_fast_when_connection_string_is_missing()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LanguageQuest"] = "",
                }));
        });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("ConnectionStrings:LanguageQuest", ex.ToString(), StringComparison.Ordinal);
    }
}
