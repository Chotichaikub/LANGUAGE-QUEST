using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LanguageQuest.Api.Tests;

public sealed class AuthSetupTests
{
    [Fact]
    public void Api_fails_fast_outside_development_when_jwt_signing_key_is_missing()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LanguageQuest"] = "Server=unused;Database=unused",
                    ["Jwt:SigningKey"] = "",
                }));
        });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Jwt:SigningKey", ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Api_rejects_a_signing_key_shorter_than_32_bytes()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:LanguageQuest"] = "Server=unused;Database=unused",
                    ["Jwt:SigningKey"] = "too-short",
                }));
        });

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Jwt:SigningKey", ex.ToString(), StringComparison.Ordinal);
    }
}
