using LanguageQuest.Client.World;

namespace LanguageQuest.Client.Tests;

/// <summary>MVP2 world: the town plan is consistent (no overlaps, doors face roads, NPC slots inside buildings).</summary>
public sealed class WorldLayoutTests
{
    [Fact]
    public void Codes_are_unique_and_every_location_has_a_zone()
    {
        Assert.Equal(8, WorldLayout.Zones.Count); // world expansion: COMMUNITY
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
    [InlineData(40f, 117f, "Clinic · Community Services")]
    [InlineData(-30f, 38f, "Library · School")]
    [InlineData(45f, 110f, "Outside · near Community Services")]
    public void The_hud_says_where_the_player_is(float x, float z, string text) => Assert.Equal(text, WorldLayout.HereText(x, z));

    [Fact]
    public void Travel_labels_are_thai_with_english()
    {
        Assert.Equal("บ้าน (Home)", WorldLayout.TravelLabel(WorldLayout.Zones[0]));
        Assert.Equal("ย่านธุรกิจ (Business District)", WorldLayout.TravelLabel(WorldLayout.Zone("BUSINESS")!));
    }

    [Fact]
    public void Furniture_stays_inside_in_the_door_half_and_keeps_the_door_lane_free()
    {
        foreach (var l in WorldLayout.Locations)
        {
            var props = WorldLayout.Furniture(l);
            Assert.True(props.Count == 2, l.Code + " has no furniture");
            Assert.Equal(WorldLayout.FurnitureKinds(l.Code), props.Select(p => p.Kind));
            bool ns = WorldLayout.IsNorthSouth(l.Door);
            WorldLayout.DoorPoint(l, 0f, out float doorX, out float doorZ);
            float along = ns ? l.Depth : l.Width;
            // The door lane: from the door to the centre, DoorWidth + 1 m wide.
            float laneX = ns ? doorX : (doorX + l.X) / 2f, laneZ = ns ? (doorZ + l.Z) / 2f : doorZ;
            float laneW = ns ? WorldLayout.DoorWidth + 1f : along / 2f, laneD = ns ? along / 2f : WorldLayout.DoorWidth + 1f;
            foreach (var p in props)
            {
                Assert.True(p.X - p.Width / 2f > l.X - l.Width / 2f && p.X + p.Width / 2f < l.X + l.Width / 2f, $"{l.Code} {p.Kind} pokes through a wall (x)");
                Assert.True(p.Z - p.Depth / 2f > l.Z - l.Depth / 2f && p.Z + p.Depth / 2f < l.Z + l.Depth / 2f, $"{l.Code} {p.Kind} pokes through a wall (z)");
                Assert.False(WorldLayout.Overlaps(p.X, p.Z, p.Width, p.Depth, laneX, laneZ, laneW, laneD), $"{l.Code} {p.Kind} blocks the door lane");
                Assert.True(p.Height > 0f && p.Height < WorldLayout.WallHeight, $"{l.Code} {p.Kind} height");
                Assert.Equal(l.Code, p.LocationCode);
                // No NPC slot (full capacity) is covered by furniture (NPC radius 0.4 m).
                int capacity = WorldLayout.NpcCapacity(l);
                for (int i = 0; i < capacity; i++)
                {
                    WorldLayout.NpcSlot(l, i, capacity, out float x, out float z, out _);
                    Assert.False(WorldLayout.Overlaps(x, z, 0.8f, 0.8f, p.X, p.Z, p.Width, p.Depth), $"{l.Code} {p.Kind} covers NPC slot {i}");
                }
            }
            Assert.False(WorldLayout.Overlaps(props[0].X, props[0].Z, props[0].Width, props[0].Depth, props[1].X, props[1].Z, props[1].Width, props[1].Depth), l.Code + " furniture overlaps");
        }
    }

    [Fact]
    public void Street_furniture_lines_the_roads_without_blocking_anything()
    {
        var props = WorldLayout.StreetFurniture();
        Assert.True(props.Count(p => p.Kind == "Tree") >= 30, "trees: " + props.Count(p => p.Kind == "Tree"));
        Assert.True(props.Count(p => p.Kind == "Lamp") >= 30, "lamps: " + props.Count(p => p.Kind == "Lamp"));
        Assert.True(props.Count(p => p.Kind == "Bench") >= 5, "benches: " + props.Count(p => p.Kind == "Bench"));
        foreach (var p in props)
        {
            Assert.Null(p.LocationCode);
            Assert.False(WorldLayout.Blocks(p.X, p.Z, p.Width, p.Depth), $"{p.Kind} at ({p.X}, {p.Z}) blocks something");
            Assert.Null(WorldLayout.LocationAt(p.X, p.Z));
            Assert.DoesNotContain(WorldLayout.Roads, r => WorldLayout.Overlaps(p.X, p.Z, p.Width, p.Depth, r.X, r.Z, r.Width, r.Depth));
        }

        // Every zone gets some greenery within 30 m of its spawn.
        Assert.All(WorldLayout.Zones, zone => Assert.Contains(props, p => p.Kind == "Tree" && MathF.Abs(p.X - zone.SpawnX) + MathF.Abs(p.Z - zone.SpawnZ) < 30f));
        // The player starts inside the house: nothing outdoors there.
        Assert.DoesNotContain(props, p => WorldLayout.Overlaps(0f, -1f, 0.7f, 0.7f, p.X, p.Z, p.Width, p.Depth));
    }

    [Fact]
    public void Each_zone_has_its_own_wall_colour_and_a_darker_roof()
    {
        var colours = WorldLayout.Zones.Select(z =>
        {
            WorldLayout.ZoneColor(z.Code, out float r, out float g, out float b);
            WorldLayout.RoofColor(z.Code, out float rr, out float rg, out float rb);
            Assert.True(rr < r && rg < g && rb < b, z.Code + " roof is not darker");
            return (r, g, b);
        }).ToList();
        Assert.Equal(colours.Count, colours.Distinct().Count());
    }
}
