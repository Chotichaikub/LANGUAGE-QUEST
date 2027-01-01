using System.IO;
using LanguageQuest.Client.Ai;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.Learning;
using LanguageQuest.Client.NPC;
using LanguageQuest.Client.Player;
using LanguageQuest.Client.Quest;
using LanguageQuest.Client.Settings;
using LanguageQuest.Client.UI;
using LanguageQuest.Client.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace LanguageQuest.Client.Editor
{
    /// <summary>
    /// Menu: Language Quest > Create Home Test Scene.
    /// Generates Assets/Scenes/Home_Test.unity — the grey-box MVP2 world: 7 zones along one main road
    /// (Home, School, City, Travel, Office, Career Center, Business District) with every backend location as a
    /// building with a door, a sign and a LocationMarker (<see cref="WorldLayout"/>), every NPC of
    /// content/en/npcs.json in its location, movement test props near home, the capsule player, the camera,
    /// M = fast travel between zones, and the dialogue UI.
    /// Placeholder primitives only (no imported art), so nothing binary is added to Git.
    /// </summary>
    public static class HomeTestSceneCreator
    {
        public const string ScenePath = "Assets/Scenes/Home_Test.unity";
        public const string MaterialFolder = "Assets/Art/Materials/Placeholder";

        [MenuItem("Language Quest/Create Home Test Scene", priority = 2)]
        public static void CreateHomeTestScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Create the scene first; materials are loaded/created afterwards (NewScene unloads unused assets).
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var grass = GetOrCreateMaterial("Ground", new Color(0.45f, 0.65f, 0.38f));
            var wall = GetOrCreateMaterial("Wall", new Color(0.93f, 0.89f, 0.82f));
            var wood = GetOrCreateMaterial("Wood", new Color(0.55f, 0.38f, 0.24f));
            var stone = GetOrCreateMaterial("Stone", new Color(0.62f, 0.64f, 0.68f));
            var accent = GetOrCreateMaterial("Accent", new Color(0.95f, 0.55f, 0.2f));
            var player = GetOrCreateMaterial("Player", new Color(0.25f, 0.5f, 0.95f));
            var npcFriend = GetOrCreateMaterial("NpcFriend", new Color(0.35f, 0.75f, 0.45f));
            var npcBarista = GetOrCreateMaterial("NpcBarista", new Color(0.85f, 0.35f, 0.55f));
            var buildingWall = GetOrCreateMaterial("BuildingWall", new Color(0.82f, 0.84f, 0.88f));

            var environment = new GameObject("Environment").transform;
            Block("Ground", environment, new Vector3(0f, -0.5f, WorldLayout.GroundCenterZ), new Vector3(WorldLayout.GroundWidth, 1f, WorldLayout.GroundDepth), grass);

            // Roads between the zones (MVP2 world).
            var roads = new GameObject("Roads").transform;
            roads.SetParent(environment, false);
            int roadIndex = 0;
            foreach (var road in WorldLayout.Roads)
            {
                Block("Road_" + (++roadIndex), roads, new Vector3(road.X, 0.01f, road.Z), new Vector3(road.Width, 0.02f, road.Depth), stone);
            }

            // Every backend location as a building (or an open market), grouped by zone, with a sign at the door.
            var font = UiAssets.LoadFont();
            var zoneRoots = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var zone in WorldLayout.Zones)
            {
                var root = new GameObject("Zone_" + zone.Code).transform;
                root.SetParent(environment, false);
                zoneRoots[zone.Code] = root;
                Block("ZoneSignPost", root, new Vector3(zone.SpawnX + 3f, 1.2f, zone.SpawnZ + 2.5f), new Vector3(0.2f, 2.4f, 0.2f), wood);
                Label(root, zone.NameEn + "\n" + zone.NameTh, new Vector3(zone.SpawnX + 3f, 2.9f, zone.SpawnZ + 2.5f), 180f, font, 0.12f);
            }

            // Decoration (world expansion): a wall colour per zone, roofs that hide while the player is inside,
            // furniture in every building and trees/lamps/benches along the roads. Placeholder primitives only.
            var props = new PropMaterials
            {
                Wood = wood,
                Stone = stone,
                Accent = accent,
                Metal = GetOrCreateMaterial("Metal", new Color(0.45f, 0.47f, 0.5f)),
                Cloth = GetOrCreateMaterial("Cloth", new Color(0.97f, 0.97f, 0.97f)),
                Leaf = GetOrCreateMaterial("Leaf", new Color(0.22f, 0.52f, 0.25f)),
                Light = GetOrCreateMaterial("LampLight", new Color(1f, 0.93f, 0.6f)),
                Red = GetOrCreateMaterial("PostRed", new Color(0.85f, 0.16f, 0.14f)),
            };
            var roofController = new GameObject("Roofs").AddComponent<RoofController>();
            foreach (var location in WorldLayout.Locations)
            {
                WorldLayout.ZoneColor(location.ZoneCode, out float wr, out float wg, out float wb);
                WorldLayout.RoofColor(location.ZoneCode, out float rr, out float rg, out float rb);
                var zoneWall = location.Code == "HOME_HOUSE" ? wall : GetOrCreateMaterial("Wall_" + location.ZoneCode, new Color(wr, wg, wb));
                var roof = GetOrCreateMaterial("Roof_" + location.ZoneCode, new Color(rr, rg, rb));
                BuildLocation(location, zoneRoots[location.ZoneCode], zoneWall, roof, roofController, props, wood, accent, font);
            }

            var street = new GameObject("StreetFurniture").transform;
            street.SetParent(environment, false);
            foreach (var prop in WorldLayout.StreetFurniture())
            {
                BuildProp(prop, street, props);
            }

            // Movement tests near home: 15° ramp (east) and 8 steps of 0.25 m (west), each to a platform.
            var ramp = Block("Ramp_15deg", environment, new Vector3(12f, 1.035f, 10f), new Vector3(3f, 0.3f, 8f), stone);
            ramp.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);
            Block("Ramp_Platform", environment, new Vector3(12f, 1.05f, 16f), new Vector3(4f, 2.1f, 4f), stone);

            var stairs = new GameObject("Stairs_8x0.25m").transform;
            stairs.SetParent(environment, false);
            for (int i = 0; i < 8; i++)
            {
                float height = 0.25f * (i + 1);
                Block("Step_" + (i + 1), stairs, new Vector3(-12f, height / 2f, 6f + i * 0.6f), new Vector3(3f, height, 0.6f), stone);
            }
            Block("Stairs_Platform", environment, new Vector3(-12f, 1f, 12.5f), new Vector3(4f, 2f, 4f), stone);

            // Pillars near the road to test camera collision.
            Block("Pillar_A", environment, new Vector3(3.5f, 1.5f, 12f), new Vector3(1f, 3f, 1f), wall);
            Block("Pillar_B", environment, new Vector3(-3.5f, 1.5f, 15f), new Vector3(1f, 3f, 1f), wall);

            // Player: root at the feet, CharacterController for collision, capsule + "nose" as visuals only.
            var playerRoot = new GameObject("Player");
            playerRoot.transform.position = new Vector3(0f, 0.05f, -1f);
            var controller = playerRoot.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;
            controller.skinWidth = 0.05f;
            Visual(PrimitiveType.Capsule, "Body", playerRoot.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), player);
            Visual(PrimitiveType.Cube, "FacingIndicator", playerRoot.transform, new Vector3(0f, 1.45f, 0.32f), new Vector3(0.15f, 0.15f, 0.3f), accent);
            SetReference(roofController, "player", playerRoot.transform);
            var input = playerRoot.AddComponent<InputSystemPlayerInput>();
            var playerController = playerRoot.AddComponent<PlayerController>();
            var interactor = playerRoot.AddComponent<PlayerInteractor>();

            // NPCs: every NPC of content/en/npcs.json stands in its location (MVP2 world). Only the backend code is
            // stored in the scene; names, roles and dialogues come from the API (the JSON name is a fallback).
            PlaceNpcs(npcFriend, npcBarista, accent);

            Camera camera = FindMainCamera(scene);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 2.8f, -5.5f), Quaternion.Euler(15f, 0f, 0f));
            camera.nearClipPlane = 0.1f;
            var orbit = camera.gameObject.AddComponent<ThirdPersonCamera>();

            SetReference(playerController, "inputSource", input);
            SetReference(playerController, "cameraTransform", camera.transform);
            SetReference(orbit, "target", playerRoot.transform);
            SetReference(orbit, "inputSource", input);

            var hud = new GameObject("HUD").AddComponent<ControlsHud>();
            SetReference(hud, "player", playerController);

            // Dialogue UI (UI Toolkit) + controller.
            var dialogueGo = new GameObject("Dialogue");
            var document = dialogueGo.AddComponent<UIDocument>();
            document.panelSettings = UiAssets.GetOrCreatePanelSettings();
            var panel = dialogueGo.AddComponent<DialoguePanel>();
            SetReference(panel, "font", UiAssets.LoadFont());
            var dialogue = dialogueGo.AddComponent<DialogueController>();
            SetReference(dialogue, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath));
            SetReference(dialogue, "panel", panel);
            SetReference(dialogue, "inputSource", input);
            SetReference(dialogue, "interactor", interactor);
            SetReference(interactor, "inputSource", input);
            SetReference(interactor, "conversationStarter", dialogue);

            // Quest engine (Phase 5): takes over conversations that belong to a quest when signed in.
            var quest = dialogueGo.AddComponent<QuestController>();
            SetReference(quest, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath));
            SetReference(quest, "dialogue", dialogue);
            SetReference(quest, "panel", panel);
            SetReference(dialogue, "extensionSource", quest);

            // Quest Board (MVP2 M2.1): Q = learning path → quest details → play (no NPC needed).
            var board = dialogueGo.AddComponent<QuestBoardController>();
            SetReference(board, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath));
            SetReference(board, "dialogue", dialogue);
            SetReference(board, "quests", quest);

            // Learning engine (Phase 6): R = vocabulary review, P = progress.
            var learning = dialogueGo.AddComponent<LearningController>();
            SetReference(learning, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath));
            SetReference(learning, "dialogue", dialogue);

            // AI & voice (Phase 7): F = free talk with the NPC in front (backend AI gateway, offline by default).
            var freeTalk = dialogueGo.AddComponent<FreeTalkController>();
            SetReference(freeTalk, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath));
            SetReference(freeTalk, "dialogue", dialogue);
            SetReference(freeTalk, "interactor", interactor);

            // Player settings (Phase 8): O = text size, Thai translation default.
            // Fast travel between zones (MVP2 world): M.
            var travel = dialogueGo.AddComponent<ZoneTravelController>();
            SetReference(travel, "dialogue", dialogue);
            SetReference(travel, "player", controller);

            var settingsController = dialogueGo.AddComponent<SettingsController>();
            SetReference(settingsController, "dialogue", dialogue);
            SetReference(settingsController, "panel", panel);
            SetReference(settingsController, "settings", AssetDatabase.LoadAssetAtPath<ApiClientSettings>(BootSceneCreator.SettingsPath)); // M2.7 delete account

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            BuildSceneList.Ensure(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Language Quest] Created " + ScenePath + " and added it to Build Settings after Boot.");
        }

        public const string NpcContentPath = "../../content/en/npcs.json"; // relative to the Unity project folder

        [System.Serializable]
        private sealed class NpcFile
        {
            public NpcEntry[] npcs = new NpcEntry[0];
        }

        [System.Serializable]
        private sealed class NpcEntry
        {
            public string npcCode = "";
            public string displayName = "";
            public string locationCode = "";
            public int sortOrder = 0;
        }

        private static void PlaceNpcs(Material friend, Material barista, Material accent)
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", NpcContentPath));
            if (!File.Exists(path))
            {
                Debug.LogWarning("[Language Quest] " + path + " not found: placing only Sam and Mia.");
                Npc("NPC_FRIEND_SAM", "FRIEND_SAM", "Sam", new Vector3(2.5f, 0f, -3.5f), 0f, friend, accent);
                Npc("NPC_BARISTA", "BARISTA", "Mia", new Vector3(-10.5f, 0f, 55f), 90f, barista, accent);
                return;
            }

            var file = JsonUtility.FromJson<NpcFile>(File.ReadAllText(path));
            var byLocation = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<NpcEntry>>();
            foreach (var npc in file.npcs)
            {
                if (!byLocation.TryGetValue(npc.locationCode, out var list)) byLocation[npc.locationCode] = list = new System.Collections.Generic.List<NpcEntry>();
                list.Add(npc);
            }

            var parent = new GameObject("NPCs").transform;
            int placed = 0;
            foreach (var pair in byLocation)
            {
                var location = WorldLayout.Location(pair.Key);
                if (location == null)
                {
                    Debug.LogWarning("[Language Quest] No building for location " + pair.Key + "; its NPCs are not placed.");
                    continue;
                }

                pair.Value.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : string.CompareOrdinal(a.npcCode, b.npcCode));
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    var npc = pair.Value[i];
                    WorldLayout.NpcSlot(location, i, pair.Value.Count, out float x, out float z, out float yaw);
                    var body = npc.npcCode == "BARISTA" ? barista : friend;
                    var go = Npc("NPC_" + npc.npcCode, npc.npcCode, npc.displayName, new Vector3(x, 0f, z), yaw, body, accent);
                    go.transform.SetParent(parent, true);
                    placed++;
                }
            }

            Debug.Log("[Language Quest] Placed " + placed + " NPCs from " + path + ".");
        }

        private sealed class PropMaterials
        {
            public Material Wood, Stone, Accent, Metal, Cloth, Leaf, Light, Red;
        }

        /// <summary>One prop of <see cref="WorldLayout"/> as primitives (art comes later).</summary>
        private static void BuildProp(PropLayout p, Transform parent, PropMaterials m)
        {
            var center = new Vector3(p.X, p.Height / 2f, p.Z);
            var size = new Vector3(p.Width, p.Height, p.Depth);
            switch (p.Kind)
            {
                case "Tree":
                    var trunk = Block("Tree", parent, new Vector3(p.X, 1f, p.Z), new Vector3(0.35f, 2f, 0.35f), m.Wood);
                    Visual(PrimitiveType.Sphere, "Crown", trunk.transform, new Vector3(0f, 1.25f, 0f), new Vector3(p.Width / 0.35f, 1.1f, p.Depth / 0.35f), m.Leaf);
                    break;
                case "Lamp":
                    var pole = Block("Lamp", parent, center, size, m.Metal);
                    Visual(PrimitiveType.Sphere, "Light", pole.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 0.12f, 1.8f), m.Light);
                    break;
                case "Bed":
                case "HospitalBed":
                    var bed = Block(p.Kind, parent, center, size, p.Kind == "Bed" ? m.Wood : m.Metal);
                    Visual(PrimitiveType.Cube, "Mattress", bed.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 0.2f, 0.95f), m.Cloth);
                    break;
                case "Shelf":
                case "Cabinet":
                case "Rack":
                    Block(p.Kind, parent, center, size, m.Wood);
                    break;
                case "Counter":
                    var counter = Block("Counter", parent, center, size, m.Stone);
                    Visual(PrimitiveType.Cube, "Top", counter.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.04f, 0.06f, 1.04f), m.Wood);
                    break;
                case "Atm":
                    var atm = Block("Atm", parent, new Vector3(p.X, p.Height / 2f, p.Z), new Vector3(Mathf.Min(p.Width, 0.9f), p.Height, Mathf.Min(p.Depth, 0.9f)), m.Metal);
                    Visual(PrimitiveType.Cube, "Screen", atm.transform, new Vector3(0f, 0.2f, 0f), new Vector3(1.02f, 0.2f, 1.02f), m.Light);
                    break;
                case "PostBox":
                    Block("PostBox", parent, new Vector3(p.X, p.Height / 2f, p.Z), new Vector3(Mathf.Min(p.Width, 0.8f), p.Height, Mathf.Min(p.Depth, 0.8f)), m.Red);
                    break;
                case "Sofa":
                case "Bench":
                    Block(p.Kind, parent, center, size, p.Kind == "Sofa" ? m.Accent : m.Wood);
                    break;
                default: // Table, Desk, Stall
                    Block(p.Kind, parent, center, size, m.Wood);
                    break;
            }
        }

        private static void BuildLocation(LocationLayout l, Transform zone, Material wall, Material roofMaterial, RoofController roofs, PropMaterials props, Material wood, Material accent, Font font)
        {
            var root = new GameObject(l.Code).transform;
            root.SetParent(zone, false);
            float h = WorldLayout.WallHeight;
            if (l.Open)
            {
                // Open market street: stalls along the back, no walls.
                for (int i = -1; i <= 1; i++)
                {
                    Block("Stall_" + (i + 2), root, new Vector3(l.X + 2.8f, 0.5f, l.Z + i * 2.5f), new Vector3(1.2f, 1f, 2f), wood);
                }
            }
            else
            {
                Wall(root, l, DoorSide.North, wall, h);
                Wall(root, l, DoorSide.South, wall, h);
                Wall(root, l, DoorSide.East, wall, h);
                Wall(root, l, DoorSide.West, wall, h);
            }

            WorldLayout.DoorPoint(l, 0.5f, out float sx, out float sz); // clear of the roof overhang (0.3 m)
            float signYaw = l.Door == DoorSide.North ? 180f : l.Door == DoorSide.South ? 0f : l.Door == DoorSide.East ? 270f : 90f;
            var sign = Block("Sign", root, new Vector3(sx, h + 0.45f, sz), WorldLayout.IsNorthSouth(l.Door) ? new Vector3(3.2f, 0.9f, 0.15f) : new Vector3(0.15f, 0.9f, 3.2f), accent);
            sign.isStatic = true;
            WorldLayout.DoorPoint(l, 0.62f, out float lx, out float lz);
            Label(root, l.NameEn + "\n" + l.NameTh, new Vector3(lx, h + 0.45f, lz), signYaw, font, 0.08f);

            if (!l.Open)
            {
                // Roof (hidden by RoofController while the player is inside, so the camera sees in).
                var roof = Block("Roof", root, new Vector3(l.X, h + 0.1f, l.Z), new Vector3(l.Width + 0.6f, 0.2f, l.Depth + 0.6f), roofMaterial);
                roofs.Add(l.Code, roof.GetComponent<Renderer>());
            }

            foreach (var prop in WorldLayout.Furniture(l))
            {
                BuildProp(prop, root, props);
            }

            // Trigger area so gameplay can tell where the player is (backend Locations.LocationCode).
            Marker("Location_" + l.Code, root, l.Code, l.NameEn, new Vector3(l.X, 1f, l.Z), new Vector3(l.Width - 0.6f, 2f, l.Depth - 0.6f));
        }

        private static void Wall(Transform root, LocationLayout l, DoorSide side, Material material, float h)
        {
            const float t = 0.3f;
            bool ns = WorldLayout.IsNorthSouth(side);
            float length = ns ? l.Width + t : l.Depth;
            float cx = side == DoorSide.East ? l.X + l.Width / 2f : side == DoorSide.West ? l.X - l.Width / 2f : l.X;
            float cz = side == DoorSide.North ? l.Z + l.Depth / 2f : side == DoorSide.South ? l.Z - l.Depth / 2f : l.Z;
            if (side != l.Door)
            {
                Block("Wall_" + side, root, new Vector3(cx, h / 2f, cz), ns ? new Vector3(length, h, t) : new Vector3(t, h, length), material);
                return;
            }

            // Door wall: two pieces with a gap in the middle.
            float piece = (length - WorldLayout.DoorWidth) / 2f;
            float offset = WorldLayout.DoorWidth / 2f + piece / 2f;
            for (int s = -1; s <= 1; s += 2)
            {
                var position = ns ? new Vector3(cx + s * offset, h / 2f, cz) : new Vector3(cx, h / 2f, cz + s * offset);
                Block("Wall_" + side + (s < 0 ? "_A" : "_B"), root, position, ns ? new Vector3(piece, h, t) : new Vector3(t, h, piece), material);
            }
        }

        private static void Label(Transform parent, string text, Vector3 position, float yaw, Font font, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.color = Color.black;
            if (font != null)
            {
                mesh.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        private static GameObject Npc(string name, string code, string fallbackName, Vector3 position, float yaw, Material body, Material accent)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.9f, 0f);
            collider.height = 1.8f;
            collider.radius = 0.35f;
            Visual(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), body);
            Visual(PrimitiveType.Cube, "FacingIndicator", root.transform, new Vector3(0f, 1.45f, 0.32f), new Vector3(0.15f, 0.15f, 0.3f), accent);
            root.AddComponent<NpcCharacter>().Configure(code, fallbackName);
            return root;
        }


        private static GameObject Block(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        private static void Visual(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Marker(string name, Transform parent, string code, string label, Vector3 position, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<LocationMarker>().Configure(code, label);
        }

        private static Camera FindMainCamera(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var cam = root.GetComponent<Camera>();
                if (cam != null) return cam;
            }
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            return go.AddComponent<Camera>();
        }

        private static void SetReference(Object component, string field, Object value) => UiAssets.SetReference(component, field, value);

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = MaterialFolder + "/Placeholder_" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            EnsureFolder(MaterialFolder);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Placeholder_" + name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            AssetDatabase.CreateAsset(material, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static void EnsureFolder(string folder) => UiAssets.EnsureFolder(folder);
    }
}
