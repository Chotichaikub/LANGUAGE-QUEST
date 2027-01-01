using LanguageQuest.Client.World;

namespace LanguageQuest.Client.Tests;

/// <summary>MVP2 world: the town plan is consistent (no overlaps, doors face roads, NPC slots inside buildings).</summary>
public sealed class WorldLayoutTests
{
    [Fact]
    public void Codes_are_unique_and_every_location_has_a_zone()
    {
        Assert.Equal(7, WorldLayout.Zones.Count);
        Assert.Equal(WorldLayout.Zones.Count, WorldLayout.Zones.Select(z => z.Code).Distinct().Count());
        Assert.Equal(WorldLayout.Locations.Count, WorldLayout.Locations.Select(l => l.Code).Distinct().Count());
        Assert.All(WorldLayout.Locations, l => Assert.NotNull(WorldLayout.Zone(l.ZoneCode)));
        Assert.All(WorldLayout.Zones, z => Assert.Contains(WorldLayout.Locations, l => l.ZoneCode == z.Code));
        Assert.All(WorldLayout.Locations, l => Assert.StartsWith(l.ZoneCode + "_", l.Code, StringComparison.Ordinal));
    }

    [Fact]
    public void Buildings_do_not_overlap_each_other_or_the_roads_and_stay_on_the_ground()
    {
        var all = WorldLayout.Locations;
        for (int i = 0; i < all.Count; i++)
        {
            for (int j = i + 1; j < all.Count; j++)
            {
                var (a, b) = (all[i], all[j]);
                Assert.False(WorldLayout.Overlaps(a.X, a.Z, a.Width + 1f, a.Depth + 1f, b.X, b.Z, b.Width, b.Depth), a.Code + " overlaps " + b.Code);
            }

            foreach (var road in WorldLayout.Roads)
                Assert.False(WorldLayout.Overlaps(all[i].X, all[i].Z, all[i].Width, all[i].Depth, road.X, road.Z, road.Width, road.Depth), all[i].Code + " is on a road");

            Assert.InRange(all[i].X, -WorldLayout.GroundWidth / 2f + all[i].Width, WorldLayout.GroundWidth / 2f - all[i].Width);
            Assert.InRange(all[i].Z, WorldLayout.GroundCenterZ - WorldLayout.GroundDepth / 2f + all[i].Depth, WorldLayout.GroundCenterZ + WorldLayout.GroundDepth / 2f - all[i].Depth);
        }
    }

    [Fact]
    public void Every_door_opens_toward_a_road_and_every_zone_spawn_is_on_a_road()
    {
        foreach (var l in WorldLayout.Locations)
        {
            WorldLayout.DoorPoint(l, 3.5f, out float x, out float z);
            Assert.True(WorldLayout.Roads.Any(r => WorldLayout.Overlaps(x, z, 0.1f, 0.1f, r.X, r.Z, r.Width, r.Depth)), l.Code + " door does not reach a road");
        }

        foreach (var zone in WorldLayout.Zones)
        {
            Assert.True(WorldLayout.Roads.Any(r => WorldLayout.Overlaps(zone.SpawnX, zone.SpawnZ, 0.1f, 0.1f, r.X, r.Z, r.Width + 1f, r.Depth + 1f)), zone.Code + " spawn is off the road");
            Assert.Null(WorldLayout.LocationAt(zone.SpawnX, zone.SpawnZ));
            Assert.Equal(zone.Code, WorldLayout.ZoneAt(zone.SpawnX, zone.SpawnZ)!.Code);
        }
    }

    [Fact]
    public void Npc_slots_stay_inside_their_building_in_the_back_half_and_face_the_door()
    {
        foreach (var l in WorldLayout.Locations)
        {
            int capacity = WorldLayout.NpcCapacity(l);
            Assert.True(capacity >= 3, l.Code + " fits only " + capacity);
            var seen = new HashSet<(float, float)>();
            for (int i = 0; i < capacity; i++)
            {
                WorldLayout.NpcSlot(l, i, capacity, out float x, out float z, out float yaw);
                Assert.True(l.Contains(x, z), $"{l.Code} slot {i} outside");
                Assert.True(seen.Add((MathF.Round(x, 2), MathF.Round(z, 2))), $"{l.Code} slot {i} repeated");
                WorldLayout.DoorPoint(l, 0f, out float dx, out float dz);
                float doorDistance = MathF.Abs(dx - x) + MathF.Abs(dz - z);
                Assert.True(doorDistance > (WorldLayout.IsNorthSouth(l.Door) ? l.Depth : l.Width) / 2f - 0.01f, $"{l.Code} slot {i} blocks the door");
                Assert.Equal(l.Door switch { DoorSide.North => 0f, DoorSide.South => 180f, DoorSide.East => 90f, _ => 270f }, yaw);
            }
        }
    }

    [Theory]
    [InlineData(0f, 0f, "Player's House · Home")]
    [InlineData(-9f, 55f, "Coffee Shop · City")]
    [InlineData(45f, 40f, "Airport · Travel")]
    [InlineData(0f, 30f, "Outside · near Home")]
    [InlineData(-45f, 90f, "Outside · near Office")]
    public void The_hud_says_where_the_player_is(float x, float z, string text) => Assert.Equal(text, WorldLayout.HereText(x, z));

    [Fact]
    public void Travel_labels_are_thai_with_english()
    {
        Assert.Equal("บ้าน (Home)", WorldLayout.TravelLabel(WorldLayout.Zones[0]));
        Assert.Equal("ย่านธุรกิจ (Business District)", WorldLayout.TravelLabel(WorldLayout.Zone("BUSINESS")!));
    }
}
