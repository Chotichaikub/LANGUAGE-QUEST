using System.Net.Http.Json;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Client.World;

namespace LanguageQuest.Api.Tests;

/// <summary>MVP2 world: the Unity town plan covers every backend zone/location and has room for every NPC.</summary>
public sealed class WorldLayoutContractTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public WorldLayoutContractTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_backend_zone_and_location_has_a_place_in_the_world()
    {
        var zones = await _client.GetFromJsonAsync<List<ZoneDto>>("/api/v1/world/zones", Ct);
        Assert.Equal(zones!.Select(z => z.ZoneCode).Order(), WorldLayout.Zones.Select(z => z.Code).Order());
        var backend = zones!.SelectMany(z => z.Locations.Select(l => (Zone: z.ZoneCode, l.LocationCode))).OrderBy(x => x.LocationCode).ToList();
        Assert.Equal(backend, WorldLayout.Locations.Select(l => (Zone: l.ZoneCode, LocationCode: l.Code)).OrderBy(x => x.LocationCode));
    }

    [Fact]
    public async Task Every_npc_fits_in_its_building()
    {
        var npcs = await _client.GetFromJsonAsync<List<NpcDto>>("/api/v1/npcs", Ct);
        foreach (var group in npcs!.GroupBy(n => n.LocationCode))
        {
            var location = WorldLayout.Location(group.Key!);
            Assert.True(location is not null, "No building for " + group.Key);
            Assert.True(group.Count() <= WorldLayout.NpcCapacity(location!), $"{group.Key}: {group.Count()} NPCs, room for {WorldLayout.NpcCapacity(location!)}");
            for (int i = 0; i < group.Count(); i++)
            {
                WorldLayout.NpcSlot(location!, i, group.Count(), out float x, out float z, out _);
                Assert.DoesNotContain(WorldLayout.Furniture(location!), p => WorldLayout.Overlaps(x, z, 0.8f, 0.8f, p.X, p.Z, p.Width, p.Depth));
            }
        }
    }
}
