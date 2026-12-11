using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Catalog;

namespace LanguageQuest.Api.Tests;

public sealed class CatalogEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _anonymous;

    public CatalogEndpointTests() => _anonymous = _factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _anonymous.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Languages_are_public_and_english_is_the_only_active_one()
    {
        var languages = await _anonymous.GetFromJsonAsync<List<LanguageDto>>("/api/v1/languages", Ct);

        Assert.NotNull(languages);
        Assert.Equal(new[] { "en", "ja", "ko" }, languages.Select(l => l.LanguageCode));
        Assert.Equal(new[] { true, false, false }, languages.Select(l => l.IsActive));
    }

    [Fact]
    public async Task Zones_are_public_ordered_and_include_their_locations()
    {
        var zones = await _anonymous.GetFromJsonAsync<List<ZoneDto>>("/api/v1/world/zones", Ct);

        Assert.NotNull(zones);
        Assert.Equal(new[] { "HOME", "SCHOOL", "CITY", "TRAVEL", "OFFICE" }, zones.Select(z => z.ZoneCode)); // M2.2: TRAVEL
        Assert.Equal(new[] { "TRAVEL_AIRPORT", "TRAVEL_HOTEL", "TRAVEL_TOUR_DESK" }, zones.Single(z => z.ZoneCode == "TRAVEL").Locations.Select(l => l.LocationCode));
        var city = zones.Single(z => z.ZoneCode == "CITY");
        Assert.Equal("CITY_COFFEE_SHOP", city.Locations[0].LocationCode);
        Assert.Equal("Locations/City/CoffeeShop", city.Locations[0].AssetKey);
        Assert.Equal(3, zones.Single(z => z.ZoneCode == "OFFICE").RequiredLevel);
    }

    [Fact]
    public async Task Quests_require_a_token()
    {
        var response = await _anonymous.GetAsync("/api/v1/quests", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task New_player_sees_the_full_catalog_with_office_locked()
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var quests = await client.GetFromJsonAsync<List<QuestSummaryDto>>("/api/v1/quests", Ct);

            Assert.NotNull(quests);
            Assert.Equal(27, quests.Count); // 23 A1–A2 quests + 2 checkpoints (M2.3) + 2 planned B1 quests
            Assert.Equal("A1-HOME-001", quests[0].QuestCode); // MVP2 codes (renamed from HOME-001 …)
            var coffee = quests.Single(q => q.QuestCode == "A1-CITY-001");
            Assert.Equal(("Available", "A1", "CITY_COFFEE_SHOP", 50, 10),
                (coffee.Status, coffee.LevelCode, coffee.LocationCode, coffee.RewardExp, coffee.RewardCoins));
            // A new player starts at the two entry points; everything else waits for its prerequisites (or level).
            Assert.Equal(["A1-CITY-001", "A1-HOME-001"], quests.Where(q => q.Status == "Available").Select(q => q.QuestCode).Order());
            Assert.All(quests.Where(q => q.ZoneCode == "OFFICE"), q => Assert.Equal("Locked", q.Status));
        }
    }

    [Theory]
    [InlineData("?levelCode=a1", 13)]
    [InlineData("?zoneCode=city", 7)]
    [InlineData("?zoneCode=CITY&levelCode=A2", 3)]
    [InlineData("?zoneCode=travel", 5)]
    [InlineData("?languageCode=EN", 27)]
    [InlineData("?zoneCode=nowhere", 0)]
    public async Task Quests_can_be_filtered(string query, int expectedCount)
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var quests = await client.GetFromJsonAsync<List<QuestSummaryDto>>($"/api/v1/quests{query}", Ct);

            Assert.NotNull(quests);
            Assert.Equal(expectedCount, quests.Count);
        }
    }

    [Theory]
    [InlineData("?levelCode=Z9")]
    [InlineData("?levelCode=3")]
    [InlineData("?languageCode=ja")] // exists but not active yet
    [InlineData("?languageCode=xx")]
    public async Task Quests_reject_invalid_filters_with_400(string query)
    {
        var (client, _) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var response = await client.GetAsync($"/api/v1/quests{query}", Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }
}
