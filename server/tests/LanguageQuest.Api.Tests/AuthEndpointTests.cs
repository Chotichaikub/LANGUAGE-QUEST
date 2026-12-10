using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Players;

namespace LanguageQuest.Api.Tests;

public sealed class AuthEndpointTests : IDisposable
{
    private const string Password = "Passw0rd!";
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public AuthEndpointTests() => _client = _factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Register_creates_user_and_player_and_returns_a_working_token()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("  Oum@Example.com ", Password, "Oum", "Oum Hero"), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/v1/players/me", response.Headers.Location?.OriginalString);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Ct);
        Assert.NotNull(auth);
        Assert.Equal("Bearer", auth.TokenType);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.True(auth.ExpiresAtUtc > DateTimeOffset.UtcNow);

        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/players/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meResponse = await _client.SendAsync(me, Ct);

        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var player = await meResponse.Content.ReadFromJsonAsync<PlayerProfileDto>(Ct);
        Assert.NotNull(player);
        Assert.Equal(auth.PlayerId, player.PlayerId);
        Assert.Equal("oum@example.com", player.Email); // normalized
        Assert.Equal("Oum", player.DisplayName);
        Assert.Equal("Oum Hero", player.CharacterName);
        Assert.Equal(1, player.PlayerLevel);
        Assert.Equal(0, player.TotalExp);
        Assert.Equal(0, player.Coins);
        var language = Assert.Single(player.Languages);
        Assert.Equal("en", language.LanguageCode);
        Assert.Equal("A1", language.CurrentLevel);
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_case_insensitively()
    {
        await _factory.CreateAuthenticatedClientAsync("dup@example.com", Ct);

        var response = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("DUP@example.com", Password, "Another"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Register_returns_validation_problem_for_bad_input()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("not-an-email", "short", "", "<script>"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var errors = doc.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("password", out _));
        Assert.True(errors.TryGetProperty("displayName", out _));
        Assert.True(errors.TryGetProperty("characterName", out _));
    }

    [Fact]
    public async Task Login_returns_token_for_valid_credentials()
    {
        await _factory.CreateAuthenticatedClientAsync("login@example.com", Ct);

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("Login@Example.com", Password), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Ct);
        Assert.False(string.IsNullOrWhiteSpace(auth?.AccessToken));
    }

    [Theory]
    [InlineData("login2@example.com", "WrongPassw0rd")]
    [InlineData("nobody@example.com", Password)]
    public async Task Login_fails_with_the_same_401_for_wrong_password_and_unknown_email(string email, string password)
    {
        await _factory.CreateAuthenticatedClientAsync("login2@example.com", Ct);

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("Invalid email or password.", doc.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Responses_never_contain_the_password_or_its_hash()
    {
        var register = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("secret@example.com", Password, "Secret"), Ct);
        var registerBody = await register.Content.ReadAsStringAsync(Ct);
        var auth = JsonSerializer.Deserialize<AuthResponse>(registerBody, JsonSerializerOptions.Web)!;

        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/players/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meBody = await (await _client.SendAsync(me, Ct)).Content.ReadAsStringAsync(Ct);

        foreach (var body in new[] { registerBody, meBody })
        {
            Assert.DoesNotContain(Password, body, StringComparison.Ordinal);
            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Players_me_requires_a_token()
    {
        var response = await _client.GetAsync("/api/v1/players/me", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Players_me_rejects_a_tampered_token()
    {
        var (_, auth) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        var tampered = auth.AccessToken[..^4] + (auth.AccessToken.EndsWith("AAAA", StringComparison.Ordinal) ? "BBBB" : "AAAA");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/players/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tampered);
        var response = await _client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
