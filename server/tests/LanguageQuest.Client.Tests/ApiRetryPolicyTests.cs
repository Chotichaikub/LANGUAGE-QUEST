using LanguageQuest.Client.Api;

namespace LanguageQuest.Client.Tests;

public sealed class ApiRetryPolicyTests
{
    [Theory]
    [InlineData("GET", 0, 1, true)]    // connection dropped
    [InlineData("GET", 503, 1, true)]  // API restarting
    [InlineData("GET", 502, 1, true)]
    [InlineData("GET", 504, 1, true)]
    [InlineData("GET", 0, 2, false)]   // only one retry
    [InlineData("GET", 500, 1, false)] // a real server error is not hidden
    [InlineData("GET", 404, 1, false)]
    [InlineData("GET", 401, 1, false)]
    [InlineData("POST", 0, 1, false)]  // never repeat an action automatically
    [InlineData("POST", 503, 1, false)]
    public void Only_gets_with_transient_failures_are_retried_once(string method, long status, int attempt, bool expected) =>
        Assert.Equal(expected, ApiRetryPolicy.ShouldRetry(method, status, attempt));
}
