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
    /// Generates Assets/Scenes/Home_Test.unity — a grey-box test environment for Phase 3:
    /// house with a doorway, path to a Coffee Shop block, a 15° ramp, stairs, pillars for camera collision,
    /// a capsule player (CharacterController + Input System), the third-person camera, NPCs Sam (house) and
    /// Mia the barista (coffee shop counter), and the dialogue UI.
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

            var environment = new GameObject("Environment").transform;

            Block("Ground", environment, new Vector3(0f, -0.5f, 10f), new Vector3(60f, 1f, 70f), grass);

            // House (HOME_HOUSE): 10 x 10 m, doorway 2 m wide in the north wall.
            var house = new GameObject("House").transform;
            house.SetParent(environment, false);
            Block("Wall_North_L", house, new Vector3(-3f, 1.5f, 5f), new Vector3(4f, 3f, 0.3f), wall);
            Block("Wall_North_R", house, new Vector3(3f, 1.5f, 5f), new Vector3(4f, 3f, 0.3f), wall);
            Block("Wall_South", house, new Vector3(0f, 1.5f, -5f), new Vector3(10.3f, 3f, 0.3f), wall);
            Block("Wall_East", house, new Vector3(5f, 1.5f, 0f), new Vector3(0.3f, 3f, 10f), wall);
            Block("Wall_West", house, new Vector3(-5f, 1.5f, 0f), new Vector3(0.3f, 3f, 10f), wall);
            Block("Table", house, new Vector3(-3f, 0.4f, -3f), new Vector3(2f, 0.8f, 1f), wood);
            Marker("Location_HOME_HOUSE", house, "HOME_HOUSE", "Player's House", new Vector3(0f, 1f, 0f), new Vector3(9.4f, 2f, 9.4f));

            // Coffee Shop block (CITY_COFFEE_SHOP) at the end of the path; trigger zone in front of the door.
            var shop = new GameObject("CoffeeShop").transform;
            shop.SetParent(environment, false);
            Block("Building", shop, new Vector3(0f, 1.5f, 25f), new Vector3(8f, 3f, 5f), wood);
            Block("Sign", shop, new Vector3(0f, 3.4f, 22.4f), new Vector3(3f, 0.8f, 0.2f), accent);
            Block("Path", environment, new Vector3(0f, 0.01f, 13.5f), new Vector3(2f, 0.02f, 17f), stone);
            Block("Counter", shop, new Vector3(0f, 0.5f, 21.5f), new Vector3(3f, 1f, 0.6f), wall);
            Marker("Location_CITY_COFFEE_SHOP", shop, "CITY_COFFEE_SHOP", "Coffee Shop", new Vector3(0f, 1f, 20.5f), new Vector3(6f, 2f, 3f));

            // Movement tests: 15° ramp (east) and 8 steps of 0.25 m (west), each to a platform.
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

            // Pillars near the path to test camera collision.
            Block("Pillar_A", environment, new Vector3(3.5f, 1.5f, 12f), new Vector3(1f, 3f, 1f), wall);
            Block("Pillar_B", environment, new Vector3(-3.5f, 1.5f, 15f), new Vector3(1f, 3f, 1f), wall);

            // Player: root at the feet, CharacterController for collision, capsule + "nose" as visuals only.
            var playerRoot = new GameObject("Player");
            playerRoot.transform.position = new Vector3(0f, 0.05f, -2f);
            var controller = playerRoot.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;
            controller.skinWidth = 0.05f;
            Visual(PrimitiveType.Capsule, "Body", playerRoot.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), player);
            Visual(PrimitiveType.Cube, "FacingIndicator", playerRoot.transform, new Vector3(0f, 1.45f, 0.32f), new Vector3(0.15f, 0.15f, 0.3f), accent);
            var input = playerRoot.AddComponent<InputSystemPlayerInput>();
            var playerController = playerRoot.AddComponent<PlayerController>();
            var interactor = playerRoot.AddComponent<PlayerInteractor>();

            // NPCs (Phase 4): only the backend code is stored in the scene; names and dialogues come from the API.
            Npc("NPC_FRIEND_SAM", "FRIEND_SAM", "Sam", new Vector3(2.5f, 0f, 2f), 225f, npcFriend, accent);
            Npc("NPC_BARISTA", "BARISTA", "Mia", new Vector3(0f, 0f, 22.15f), 180f, npcBarista, accent);

            Camera camera = FindMainCamera(scene);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 2.8f, -6.5f), Quaternion.Euler(15f, 0f, 0f));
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

        private static void Npc(string name, string code, string fallbackName, Vector3 position, float yaw, Material body, Material accent)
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
