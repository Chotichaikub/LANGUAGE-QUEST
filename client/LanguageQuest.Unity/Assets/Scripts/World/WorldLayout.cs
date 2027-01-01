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

    /// <summary>
    /// The town plan (MVP2 world): 7 zones around one main road, each backend location as a building.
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
        };

        public static readonly IReadOnlyList<LocationLayout> Locations = new[]
        {
            L("HOME_HOUSE", "HOME", "Player's House", "บ้านของคุณ", 0f, 0f, 10f, 10f, DoorSide.North),
            L("SCHOOL_CLASSROOM", "SCHOOL", "Classroom", "ห้องเรียน", -45f, 38f, 12f, 10f, DoorSide.South),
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
        };

        /// <summary>Main road (north–south) and the two cross roads to the side zones.</summary>
        public static readonly IReadOnlyList<RoadLayout> Roads = new[]
        {
            new RoadLayout { X = 0f, Z = 67.5f, Width = 4f, Depth = 125f },   // z 5..130
            new RoadLayout { X = 0f, Z = 30f, Width = 120f, Depth = 4f },    // x -60..60
            new RoadLayout { X = 0f, Z = 90f, Width = 120f, Depth = 4f },
        };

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
