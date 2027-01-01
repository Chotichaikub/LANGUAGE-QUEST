// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;
using System.Collections.Generic;

namespace LanguageQuest.Client.World
{
    /// <summary>Which wall of a building has the door (it faces the road).</summary>
    public enum DoorSide
    {
        North = 0, // +z
        South = 1, // -z
        East = 2,  // +x
        West = 3,  // -x
    }

    /// <summary>A zone of the world: where fast travel puts the player, names for signs and menus.</summary>
    public sealed class ZoneLayout
    {
        public string Code;
        public string NameEn;
        public string NameTh;
        public float SpawnX;
        public float SpawnZ;
    }

    /// <summary>A location (backend Locations.LocationCode): a building with a door, or an open area.</summary>
    public sealed class LocationLayout
    {
        public string Code;
        public string ZoneCode;
        public string NameEn;
        public string NameTh;
        public float X;
        public float Z;
        public float Width;   // along x
        public float Depth;   // along z
        public DoorSide Door;
        public bool Open;     // no walls (street, market)

        public bool Contains(float x, float z) =>
            Math.Abs(x - X) <= Width / 2f && Math.Abs(z - Z) <= Depth / 2f;
    }

    /// <summary>A straight road segment (axis-aligned rectangle).</summary>
    public sealed class RoadLayout
    {
        public float X;
        public float Z;
        public float Width;
        public float Depth;
    }

    /// <summary>A piece of furniture or street furniture (placeholder primitive; art comes later).</summary>
    public sealed class PropLayout
    {
        public string Kind;   // Bed, Table, Desk, Shelf, Counter, Sofa, Bench, HospitalBed, Cabinet, Atm, PostBox, Rack, Stall, Tree, Lamp
        public string LocationCode; // null = outdoors
        public float X;
        public float Z;
        public float Width;   // along x
        public float Depth;   // along z
        public float Height;
    }

    /// <summary>
    /// The town plan (MVP2 world): 8 zones around one main road, each backend location as a building.
    /// Pure data + math so the scene generator, the HUD, fast travel and the tests share one source.
    /// Only codes and geometry live here; quests, NPC names and dialogues stay data-driven on the server.
    /// </summary>
    public static class WorldLayout
    {
        public const float WallHeight = 3f;
        public const float DoorWidth = 2.4f;
        public const float NpcSpacing = 1.5f;

        // Ground: x -70..70, z -15..135.
        public const float GroundCenterZ = 60f;
        public const float GroundWidth = 140f;
        public const float GroundDepth = 150f;

        public static readonly IReadOnlyList<ZoneLayout> Zones = new[]
        {
            new ZoneLayout { Code = "HOME", NameEn = "Home", NameTh = "บ้าน", SpawnX = 0f, SpawnZ = 8f },
            new ZoneLayout { Code = "SCHOOL", NameEn = "School", NameTh = "โรงเรียน", SpawnX = -45f, SpawnZ = 30f },
            new ZoneLayout { Code = "CITY", NameEn = "City", NameTh = "ในเมือง", SpawnX = 0f, SpawnZ = 60f },
            new ZoneLayout { Code = "TRAVEL", NameEn = "Travel", NameTh = "การเดินทาง", SpawnX = 45f, SpawnZ = 30f },
            new ZoneLayout { Code = "OFFICE", NameEn = "Office", NameTh = "ออฟฟิศ", SpawnX = -45f, SpawnZ = 90f },
            new ZoneLayout { Code = "CAREER", NameEn = "Career Center", NameTh = "ศูนย์อาชีพ", SpawnX = 45f, SpawnZ = 90f },
            new ZoneLayout { Code = "BUSINESS", NameEn = "Business District", NameTh = "ย่านธุรกิจ", SpawnX = 0f, SpawnZ = 116f },
            new ZoneLayout { Code = "COMMUNITY", NameEn = "Community Services", NameTh = "บริการชุมชน", SpawnX = 45f, SpawnZ = 110f },
        };

        public static readonly IReadOnlyList<LocationLayout> Locations = new[]
        {
            L("HOME_HOUSE", "HOME", "Player's House", "บ้านของคุณ", 0f, 0f, 10f, 10f, DoorSide.North),
            L("SCHOOL_CLASSROOM", "SCHOOL", "Classroom", "ห้องเรียน", -45f, 38f, 12f, 10f, DoorSide.South),
            L("SCHOOL_LIBRARY", "SCHOOL", "Library", "ห้องสมุด", -30f, 38f, 10f, 8f, DoorSide.South),
            L("CITY_COFFEE_SHOP", "CITY", "Coffee Shop", "ร้านกาแฟ", -9f, 55f, 8f, 8f, DoorSide.East),
            L("CITY_STORE", "CITY", "Convenience Store", "ร้านสะดวกซื้อ", -9f, 66f, 8f, 8f, DoorSide.East),
            L("CITY_STREET", "CITY", "Main Street", "ถนนสายหลัก", 9f, 66f, 8f, 8f, DoorSide.West, open: true),
            L("CITY_RESTAURANT", "CITY", "Restaurant", "ร้านอาหาร", 9f, 55f, 8f, 8f, DoorSide.West),
            L("TRAVEL_AIRPORT", "TRAVEL", "Airport", "สนามบิน", 45f, 40f, 16f, 10f, DoorSide.South),
            L("TRAVEL_HOTEL", "TRAVEL", "Hotel", "โรงแรม", 38f, 21f, 10f, 8f, DoorSide.North),
            L("TRAVEL_TOUR_DESK", "TRAVEL", "Tour Desk", "เคาน์เตอร์ทัวร์", 54f, 21.5f, 8f, 7f, DoorSide.North),
            L("OFFICE_WORKSPACE", "OFFICE", "Office Workspace", "ที่ทำงาน", -45f, 98f, 14f, 10f, DoorSide.South),
            L("OFFICE_MEETING_ROOM", "OFFICE", "Meeting Room", "ห้องประชุม", -45f, 81f, 10f, 8f, DoorSide.North),
            L("CAREER_CENTER", "CAREER", "Career Center", "ศูนย์อาชีพ", 45f, 98f, 12f, 10f, DoorSide.South),
            L("CAREER_INTERVIEW_ROOM", "CAREER", "Interview Room", "ห้องสัมภาษณ์", 45f, 82f, 8f, 8f, DoorSide.North),
            L("BUSINESS_CLIENT_OFFICE", "BUSINESS", "Client Office", "สำนักงานลูกค้า", -10f, 124f, 12f, 10f, DoorSide.East),
            L("BUSINESS_VENDOR_OFFICE", "BUSINESS", "Vendor Office", "สำนักงานผู้ขาย", 9f, 124f, 10f, 8f, DoorSide.West),
            L("COMMUNITY_CLINIC", "COMMUNITY", "Clinic", "คลินิก", 40f, 117f, 10f, 8f, DoorSide.South),
            L("COMMUNITY_BANK", "COMMUNITY", "Bank", "ธนาคาร", 53f, 117f, 10f, 8f, DoorSide.South),
            L("COMMUNITY_POST_OFFICE", "COMMUNITY", "Post Office", "ไปรษณีย์", 30f, 103f, 10f, 7f, DoorSide.North),
        };

        /// <summary>Main road (north–south) and the three cross roads to the side zones.</summary>
        public static readonly IReadOnlyList<RoadLayout> Roads = new[]
        {
            new RoadLayout { X = 0f, Z = 67.5f, Width = 4f, Depth = 125f },   // z 5..130
            new RoadLayout { X = 0f, Z = 30f, Width = 120f, Depth = 4f },    // x -60..60
            new RoadLayout { X = 0f, Z = 90f, Width = 120f, Depth = 4f },
            new RoadLayout { X = 0f, Z = 110f, Width = 120f, Depth = 4f },   // Community Services (clinic, bank, post office)
        };

        /// <summary>Movement-test props near home (ramp, stairs, pillars): street furniture keeps away from them.</summary>
        public static readonly IReadOnlyList<RoadLayout> KeepClear = new[]
        {
            new RoadLayout { X = 12f, Z = 13f, Width = 5f, Depth = 12f },   // ramp + platform
            new RoadLayout { X = -12f, Z = 9.5f, Width = 5f, Depth = 11f }, // stairs + platform
            new RoadLayout { X = 0f, Z = 13.5f, Width = 9f, Depth = 5f },   // pillars
        };

        /// <summary>Wall colour per zone (placeholder look, so each zone reads at a glance).</summary>
        public static void ZoneColor(string zoneCode, out float r, out float g, out float b)
        {
            switch (zoneCode)
            {
                case "HOME": r = 0.93f; g = 0.89f; b = 0.82f; break;      // warm cream
                case "SCHOOL": r = 0.96f; g = 0.86f; b = 0.55f; break;    // school yellow
                case "CITY": r = 0.95f; g = 0.72f; b = 0.62f; break;      // terracotta
                case "TRAVEL": r = 0.62f; g = 0.82f; b = 0.93f; break;    // sky blue
                case "OFFICE": r = 0.78f; g = 0.80f; b = 0.86f; break;    // steel grey
                case "CAREER": r = 0.72f; g = 0.88f; b = 0.74f; break;    // mint
                case "BUSINESS": r = 0.62f; g = 0.66f; b = 0.78f; break;  // slate
                case "COMMUNITY": r = 0.96f; g = 0.96f; b = 0.96f; break; // clinic white
                default: r = 0.82f; g = 0.84f; b = 0.88f; break;
            }
        }

        /// <summary>Roof colour per zone: a darker shade of the wall.</summary>
        public static void RoofColor(string zoneCode, out float r, out float g, out float b)
        {
            ZoneColor(zoneCode, out r, out g, out b);
            r *= 0.6f; g *= 0.55f; b *= 0.55f;
        }

        /// <summary>The two furniture kinds of a location: [left, right] as seen from the door.</summary>
        public static string[] FurnitureKinds(string locationCode)
        {
            switch (locationCode)
            {
                case "HOME_HOUSE": return new[] { "Table", "Bed" };
                case "SCHOOL_CLASSROOM": return new[] { "Desk", "Desk" };
                case "SCHOOL_LIBRARY": return new[] { "Shelf", "Shelf" };
                case "CITY_COFFEE_SHOP": return new[] { "Table", "Counter" };
                case "CITY_STORE": return new[] { "Shelf", "Shelf" };
                case "CITY_STREET": return new[] { "Stall", "Bench" };
                case "CITY_RESTAURANT": return new[] { "Table", "Table" };
                case "TRAVEL_AIRPORT": return new[] { "Bench", "Counter" };
                case "TRAVEL_HOTEL": return new[] { "Sofa", "Counter" };
                case "TRAVEL_TOUR_DESK": return new[] { "Rack", "Counter" };
                case "OFFICE_WORKSPACE": return new[] { "Desk", "Desk" };
                case "OFFICE_MEETING_ROOM": return new[] { "Table", "Cabinet" };
                case "CAREER_CENTER": return new[] { "Desk", "Shelf" };
                case "CAREER_INTERVIEW_ROOM": return new[] { "Table", "Sofa" };
                case "BUSINESS_CLIENT_OFFICE": return new[] { "Desk", "Sofa" };
                case "BUSINESS_VENDOR_OFFICE": return new[] { "Desk", "Cabinet" };
                case "COMMUNITY_CLINIC": return new[] { "HospitalBed", "Cabinet" };
                case "COMMUNITY_BANK": return new[] { "Atm", "Counter" };
                case "COMMUNITY_POST_OFFICE": return new[] { "PostBox", "Shelf" };
                default: return new[] { "Table", "Shelf" };
            }
        }

        public static float PropHeight(string kind)
        {
            switch (kind)
            {
                case "Bed": case "HospitalBed": return 0.6f;
                case "Table": case "Desk": case "Stall": return 0.8f;
                case "Counter": return 1.05f;
                case "Sofa": case "Bench": return 0.5f;
                case "Shelf": case "Cabinet": case "Rack": return 1.9f;
                case "Atm": return 1.6f;
                case "PostBox": return 1.2f;
                case "Tree": return 4f;
                case "Lamp": return 3.2f;
                default: return 1f;
            }
        }

        /// <summary>
        /// Furniture inside a location: one piece along each side wall in the door half, so the door lane
        /// (DoorWidth + margin) and the NPC rows (the back half, see NpcSlot) stay free.
        /// </summary>
        public static List<PropLayout> Furniture(LocationLayout l)
        {
            var props = new List<PropLayout>();
            var kinds = FurnitureKinds(l.Code);
            bool ns = IsNorthSouth(l.Door);
            float across = ns ? l.Width : l.Depth;
            float along = ns ? l.Depth : l.Width;
            float laneHalf = DoorWidth / 2f + 0.5f;
            float stripWidth = Math.Min(1.6f, across / 2f - laneHalf - 0.35f);
            float stripDepth = along / 2f - 0.75f; // from near the door wall to just short of the centre
            if (stripWidth < 0.5f || stripDepth < 0.8f) return props;
            for (int side = 0; side < 2; side++)
            {
                float a = (side == 0 ? -1f : 1f) * (across / 2f - 0.35f - stripWidth / 2f);
                float b = -(0.25f + stripDepth / 2f); // negative = toward the door
                ToWorld(l, a, b, out float x, out float z);
                props.Add(new PropLayout
                {
                    Kind = kinds[side],
                    LocationCode = l.Code,
                    X = x,
                    Z = z,
                    Width = ns ? stripWidth : stripDepth,
                    Depth = ns ? stripDepth : stripWidth,
                    Height = PropHeight(kinds[side]),
                });
            }
            return props;
        }

        /// <summary>Trees, lamps and benches along every road, clear of roads, buildings, doors and test props.</summary>
        public static List<PropLayout> StreetFurniture()
        {
            var props = new List<PropLayout>();
            var spine = Roads[0];
            for (float z = spine.Z - spine.Depth / 2f + 5f; z <= spine.Z + spine.Depth / 2f; z += 10f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    TryAdd(props, "Lamp", spine.X + s * 3f, z, 0.3f, 0.3f);
                    TryAdd(props, "Tree", spine.X + s * 6f, z + 5f, 1.4f, 1.4f);
                    TryAdd(props, "Bench", spine.X + s * 3.2f, z + 2.5f, 0.6f, 1.8f);
                }
            }
            for (int i = 1; i < Roads.Count; i++)
            {
                var road = Roads[i];
                for (float x = road.X - road.Width / 2f + 5f; x <= road.X + road.Width / 2f; x += 10f)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        TryAdd(props, "Lamp", x, road.Z + s * 3f, 0.3f, 0.3f);
                        TryAdd(props, "Tree", x + 5f, road.Z + s * 6f, 1.4f, 1.4f);
                    }
                }
            }
            return props;
        }

        /// <summary>True when a street prop would block something (used by StreetFurniture and the tests).</summary>
        public static bool Blocks(float x, float z, float w, float d)
        {
            const float margin = 0.8f;
            if (Math.Abs(x) > GroundWidth / 2f - 2f || z < GroundCenterZ - GroundDepth / 2f + 2f || z > GroundCenterZ + GroundDepth / 2f - 2f) return true;
            foreach (var road in Roads)
            {
                if (Overlaps(x, z, w + margin, d + margin, road.X, road.Z, road.Width, road.Depth)) return true;
            }
            foreach (var area in KeepClear)
            {
                if (Overlaps(x, z, w, d, area.X, area.Z, area.Width, area.Depth)) return true;
            }
            foreach (var l in Locations)
            {
                if (Overlaps(x, z, w + 2f * margin, d + 2f * margin, l.X, l.Z, l.Width, l.Depth)) return true;
                DoorPoint(l, 1.5f, out float dx, out float dz);
                if (Overlaps(x, z, w, d, dx, dz, 4f, 4f)) return true; // the way in
            }
            foreach (var zone in Zones)
            {
                if (Overlaps(x, z, w, d, zone.SpawnX, zone.SpawnZ, 3f, 3f)) return true;               // where fast travel lands
                if (Overlaps(x, z, w, d, zone.SpawnX + 3f, zone.SpawnZ + 2.5f, 1.5f, 1.5f)) return true; // zone sign post
            }
            return false;
        }

        private static void TryAdd(List<PropLayout> props, string kind, float x, float z, float w, float d)
        {
            if (Blocks(x, z, w, d)) return;
            foreach (var p in props)
            {
                if (Overlaps(x, z, w + 0.5f, d + 0.5f, p.X, p.Z, p.Width, p.Depth)) return;
            }
            props.Add(new PropLayout { Kind = kind, X = x, Z = z, Width = w, Depth = d, Height = PropHeight(kind) });
        }

        /// <summary>Local (across, along toward the back wall) to world x/z, as NpcSlot does.</summary>
        public static void ToWorld(LocationLayout l, float across, float along, out float x, out float z)
        {
            switch (l.Door)
            {
                case DoorSide.North: x = l.X + across; z = l.Z - along; break;
                case DoorSide.South: x = l.X - across; z = l.Z + along; break;
                case DoorSide.East: x = l.X - along; z = l.Z - across; break;
                default: x = l.X + along; z = l.Z + across; break;
            }
        }

        public static ZoneLayout Zone(string code)
        {
            foreach (var z in Zones)
            {
                if (z.Code == code) return z;
            }
            return null;
        }

        public static LocationLayout Location(string code)
        {
            foreach (var l in Locations)
            {
                if (l.Code == code) return l;
            }
            return null;
        }

        /// <summary>The location at a point (null = outdoors).</summary>
        public static LocationLayout LocationAt(float x, float z)
        {
            foreach (var l in Locations)
            {
                if (l.Contains(x, z)) return l;
            }
            return null;
        }

        /// <summary>The zone at a point: the location's zone, else the nearest zone spawn.</summary>
        public static ZoneLayout ZoneAt(float x, float z)
        {
            var here = LocationAt(x, z);
            if (here != null) return Zone(here.ZoneCode);
            ZoneLayout best = null;
            float bestDistance = float.MaxValue;
            foreach (var zone in Zones)
            {
                float dx = zone.SpawnX - x, dz = zone.SpawnZ - z;
                float d = dx * dx + dz * dz;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = zone;
                }
            }
            return best;
        }

        /// <summary>English line for the HUD, e.g. "Coffee Shop · City".</summary>
        public static string HereText(float x, float z)
        {
            var location = LocationAt(x, z);
            var zone = ZoneAt(x, z);
            if (location != null) return location.NameEn + " · " + (zone != null ? zone.NameEn : location.ZoneCode);
            return zone != null ? "Outside · near " + zone.NameEn : "Outside";
        }

        /// <summary>Menu text for fast travel: "บ้าน (Home)".</summary>
        public static string TravelLabel(ZoneLayout zone) => zone.NameTh + " (" + zone.NameEn + ")";

        /// <summary>How many NPCs fit in one row inside the location.</summary>
        public static int NpcsPerRow(LocationLayout l)
        {
            float across = IsNorthSouth(l.Door) ? l.Width : l.Depth;
            return Math.Max(1, (int)Math.Floor((across - 2f) / NpcSpacing));
        }

        /// <summary>How many NPCs fit (rows from the back wall toward the door, leaving the door half free).</summary>
        public static int NpcCapacity(LocationLayout l)
        {
            float along = IsNorthSouth(l.Door) ? l.Depth : l.Width;
            int rows = Math.Max(1, (int)Math.Floor((along / 2f - 0.5f) / NpcSpacing));
            return rows * NpcsPerRow(l);
        }

        /// <summary>Position and facing (degrees, Unity yaw) of NPC <paramref name="index"/> of <paramref name="count"/>.</summary>
        public static void NpcSlot(LocationLayout l, int index, int count, out float x, out float z, out float yaw)
        {
            int perRow = NpcsPerRow(l);
            int row = index / perRow;
            int inRow = Math.Min(perRow, count - row * perRow);
            int col = index % perRow;
            float across = (col - (inRow - 1) / 2f) * NpcSpacing;
            float along = (IsNorthSouth(l.Door) ? l.Depth : l.Width) / 2f - 1.5f - row * NpcSpacing; // from the centre toward the back

            // "Back" is the side opposite the door; NPCs face the door.
            switch (l.Door)
            {
                case DoorSide.North: x = l.X + across; z = l.Z - along; yaw = 0f; break;
                case DoorSide.South: x = l.X + across; z = l.Z + along; yaw = 180f; break;
                case DoorSide.East: x = l.X - along; z = l.Z + across; yaw = 90f; break;
                default: x = l.X + along; z = l.Z + across; yaw = 270f; break;
            }
        }

        /// <summary>Point just outside the door (for signs).</summary>
        public static void DoorPoint(LocationLayout l, float outside, out float x, out float z)
        {
            switch (l.Door)
            {
                case DoorSide.North: x = l.X; z = l.Z + l.Depth / 2f + outside; break;
                case DoorSide.South: x = l.X; z = l.Z - l.Depth / 2f - outside; break;
                case DoorSide.East: x = l.X + l.Width / 2f + outside; z = l.Z; break;
                default: x = l.X - l.Width / 2f - outside; z = l.Z; break;
            }
        }

        public static bool IsNorthSouth(DoorSide side) => side == DoorSide.North || side == DoorSide.South;

        public static bool Overlaps(float ax, float az, float aw, float ad, float bx, float bz, float bw, float bd) =>
            Math.Abs(ax - bx) < (aw + bw) / 2f && Math.Abs(az - bz) < (ad + bd) / 2f;

        private static LocationLayout L(string code, string zone, string en, string th, float x, float z, float w, float d, DoorSide door, bool open = false) =>
            new LocationLayout { Code = code, ZoneCode = zone, NameEn = en, NameTh = th, X = x, Z = z, Width = w, Depth = d, Door = door, Open = open };
    }
}
