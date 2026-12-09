using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Api.Health;

namespace LanguageQuest.Api.Tests;

public sealed class HealthEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public HealthEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Live_returns_200_Healthy_without_touching_the_database()
    {
        _factory.Database.Behavior = _ => throw new InvalidOperationException("must not be called");

        var response = await _client.GetAsync(HealthEndpoints.LivePath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(body);
        Assert.Equal("Healthy", body.Status);
        Assert.Empty(body.Checks);
        Assert.Equal(0, _factory.Database.CallCount);
    }

    [Fact]
    public async Task Ready_returns_200_when_database_is_reachable()
    {
        _factory.Database.Behavior = _ => Task.FromResult(true);

        var response = await _client.GetAsync(HealthEndpoints.ReadyPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(body);
        Assert.Equal("Healthy", body.Status);
        var check = Assert.Single(body.Checks);
        Assert.Equal("database", check.Name);
        Assert.Equal("Healthy", check.Status);
    }

    [Fact]
    public async Task Ready_returns_503_when_database_is_unreachable()
    {
        _factory.Database.Behavior = _ => Task.FromResult(false);

        var response = await _client.GetAsync(HealthEndpoints.ReadyPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(body);
        Assert.Equal("Unhealthy", body.Status);
        Assert.Equal("Database is unreachable.", Assert.Single(body.Checks).Description);
    }

    [Fact]
    public async Task Ready_returns_503_and_hides_exception_details_when_check_throws()
    {
        _factory.Database.Behavior = _ => throw new InvalidOperationException("SECRET-CONNECTION-DETAIL");

        var response = await _client.GetAsync(HealthEndpoints.ReadyPath, TestContext.Current.CancellationToken);
        var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("SECRET-CONNECTION-DETAIL", raw, StringComparison.Ordinal);
        Assert.Contains("Database check failed.", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ready_returns_503_when_database_check_times_out()
    {
        // Simulates a hung SQL Server: never completes until the 5 s check timeout cancels it.
        _factory.Database.Behavior = async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return true;
        };

        var response = await _client.GetAsync(HealthEndpoints.ReadyPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_route_returns_404_problem_details()
    {
        var response = await _client.GetAsync("/api/v1/does-not-exist", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
