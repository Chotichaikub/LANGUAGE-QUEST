using LanguageQuest.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class JwtOptionsTests
{
    [Fact]
    public void Configured_test_key_is_accepted()
    {
        using var provider = TestServices.Build("Server=localhost;Database=Any;TrustServerCertificate=True");

        Assert.Equal(TestServices.TestSigningKey, provider.GetRequiredService<IOptions<JwtOptions>>().Value.SigningKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    [InlineData("0123456789012345678901234567890")] // 31 bytes
    public void Missing_or_short_signing_key_is_rejected_with_actionable_message(string key)
    {
        using var provider = TestServices.Build(
            "Server=localhost;Database=Any;TrustServerCertificate=True",
            new Dictionary<string, string?> { ["Jwt:SigningKey"] = key });

        var ex = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<JwtOptions>>().Value);

        Assert.Contains("Jwt:SigningKey", ex.Message, StringComparison.Ordinal);
    }
}
