using LanguageQuest.Client.Api;

namespace LanguageQuest.Client.Tests;

public sealed class ApiUrlBuilderTests
{
    [Theory]
    [InlineData("https://localhost:7250", "api/v1/health/live", "https://localhost:7250/api/v1/health/live")]
    [InlineData("https://localhost:7250/", "/api/v1/health/live", "https://localhost:7250/api/v1/health/live")]
    [InlineData("https://api.example.com/gateway/", "api/v1/quests", "https://api.example.com/gateway/api/v1/quests")]
    [InlineData("https://api.example.com", "api/v1/quests?level=A1", "https://api.example.com/api/v1/quests?level=A1")]
    [InlineData("  https://api.example.com  ", "  api/v1/languages ", "https://api.example.com/api/v1/languages")]
    public void Builds_expected_url(string baseUrl, string path, string expected) =>
        Assert.Equal(expected, ApiUrlBuilder.Build(baseUrl, path, allowInsecureLoopback: false));

    [Theory]
    [InlineData("http://localhost:5250")]
    [InlineData("http://api.example.com")]
    [InlineData("ftp://api.example.com")]
    public void Rejects_non_https_when_insecure_not_allowed(string baseUrl) =>
        Assert.Throws<ArgumentException>(() => ApiUrlBuilder.Build(baseUrl, "api/v1/health/live", false));

    [Theory]
    [InlineData("http://localhost:5250")]
    [InlineData("http://127.0.0.1:5250")]
    [InlineData("http://[::1]:5250")]
    public void Allows_http_for_loopback_only_when_opted_in(string baseUrl) =>
        Assert.StartsWith("http://", ApiUrlBuilder.Build(baseUrl, "api/v1/health/live", allowInsecureLoopback: true));

    [Theory]
    [InlineData("http://api.example.com")]
    [InlineData("http://10.0.2.2:5250")]
    public void Never_allows_http_for_non_loopback_hosts(string baseUrl) =>
        Assert.Throws<ArgumentException>(() => ApiUrlBuilder.Build(baseUrl, "api/v1/health/live", allowInsecureLoopback: true));

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("localhost:7250")]
    [InlineData("not a url")]
    [InlineData("https://api.example.com?x=1")]
    [InlineData("https://api.example.com#frag")]
    public void Rejects_invalid_base_url(string? baseUrl) =>
        Assert.Throws<ArgumentException>(() => ApiUrlBuilder.Build(baseUrl!, "api/v1/health/live", false));

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("https://evil.example.com/api")]
    [InlineData("//evil.example.com/api")]
    [InlineData("api/v1/health#x")]
    public void Rejects_invalid_relative_path(string? path) =>
        Assert.Throws<ArgumentException>(() => ApiUrlBuilder.Build("https://api.example.com", path!, false));
}
