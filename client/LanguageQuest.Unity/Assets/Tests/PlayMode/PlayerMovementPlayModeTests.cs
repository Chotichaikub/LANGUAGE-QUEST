using System.Collections;
using System.Collections.Generic;
using LanguageQuest.Client.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanguageQuest.Client.Tests
{
    /// <summary>
    /// Runs the real CharacterController/physics in Play Mode with a scripted input source
    /// (Window > General > Test Runner > PlayMode > Run All). Builds its own tiny world; no scene needed.
    /// </summary>
    public class PlayerMovementPlayModeTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created)
            {
                if (go != null) Object.Destroy(go);
            }
            _created.Clear();
        }

        [UnityTest]
        public IEnumerator Forward_input_moves_player_forward_on_flat_ground()
        {
            CreateGround();
            var (player, input) = CreatePlayer(new Vector3(0f, 0.05f, 0f));
            yield return null;
            Vector3 start = player.transform.position;

            input.State = Move(0f, 1f);
            yield return new WaitForSeconds(0.6f);

            Vector3 moved = player.transform.position - start;
            Assert.Greater(moved.z, 0.8f, "player should have walked forward (+Z)");
            Assert.Less(Mathf.Abs(moved.x), 0.05f, "no sideways drift");
            Assert.IsTrue(player.IsGrounded, "player should stay grounded");
        }

        [UnityTest]
        public IEnumerator Player_falls_and_lands_on_the_ground()
        {
            CreateGround();
            var (player, _) = CreatePlayer(new Vector3(0f, 2f, 0f));

            yield return new WaitForSeconds(1.2f);

            Assert.IsTrue(player.IsGrounded);
            Assert.That(player.transform.position.y, Is.InRange(-0.1f, 0.2f));
        }

        [UnityTest]
        public IEnumerator Sprint_reaches_a_higher_speed_than_walking()
        {
            CreateGround();
            var (player, input) = CreatePlayer(new Vector3(0f, 0.05f, 0f));

            input.State = Move(0f, 1f);
            yield return new WaitForSeconds(0.6f);
            float walk = player.CurrentSpeed;

            input.State = Move(0f, 1f, sprint: true);
            yield return new WaitForSeconds(0.6f);
            float run = player.CurrentSpeed;

            Assert.AreEqual(player.WalkSpeed, walk, 0.05f);
            Assert.AreEqual(player.RunSpeed, run, 0.05f);
        }

        [UnityTest]
        public IEnumerator Movement_follows_camera_yaw()
        {
            CreateGround();
            var (player, input) = CreatePlayer(new Vector3(0f, 0.05f, 0f));
            var cameraRig = Track(new GameObject("CameraYaw90"));
            cameraRig.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            player.SetCameraTransform(cameraRig.transform);
            yield return null;
            Vector3 start = player.transform.position;

            input.State = Move(0f, 1f);
            yield return new WaitForSeconds(0.6f);

            Vector3 moved = player.transform.position - start;
            Assert.Greater(moved.x, 0.8f, "forward with camera yaw 90 is +X");
            Assert.Less(Mathf.Abs(moved.z), 0.05f);
            Assert.AreEqual(90f, player.transform.eulerAngles.y, 1f, "player turns to face where it walks");
        }

        [UnityTest]
        public IEnumerator Player_falling_out_of_the_world_respawns()
        {
            var (player, _) = CreatePlayer(new Vector3(0f, -19f, 0f)); // no ground

            yield return new WaitForSeconds(0.5f);

            Assert.GreaterOrEqual(player.RespawnCount, 1);
        }

        [UnityTest]
        public IEnumerator Camera_moves_in_front_of_a_wall_behind_the_player()
        {
            CreateGround();
            var (player, input) = CreatePlayer(new Vector3(0f, 0.05f, 0f));
            var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 2f, -2f);
            wall.transform.localScale = new Vector3(10f, 6f, 0.5f);
            Physics.SyncTransforms();

            var camera = Track(new GameObject("TestCamera")).AddComponent<ThirdPersonCamera>();
            camera.SetInput(input);
            camera.SetTarget(player.transform);
            yield return null;
            yield return null;

            Assert.Less(camera.CurrentDistance, 2.5f, "camera should be pulled in front of the wall");
            Assert.Greater(camera.transform.position.z, -1.75f, "camera must not be behind the wall");
        }

        [UnityTest]
        public IEnumerator Camera_look_input_rotates_and_pitch_is_clamped()
        {
            var (player, input) = CreatePlayer(new Vector3(0f, 0.05f, 0f));
            var camera = Track(new GameObject("TestCamera")).AddComponent<ThirdPersonCamera>();
            camera.SetInput(input);
            camera.SetTarget(player.transform);

            input.State = new PlayerInputState(Vector2.zero, new Vector2(30f, -500f), false, false);
            yield return null;
            input.State = default;
            yield return null;

            // One or two LateUpdates may have consumed the look delta depending on frame timing.
            Assert.That(camera.Yaw, Is.EqualTo(30f).Within(0.01f).Or.EqualTo(60f).Within(0.01f));
            Assert.AreEqual(70f, camera.Pitch, 0.01f, "looking far down is clamped to maxPitch");
        }

        private static PlayerInputState Move(float x, float y, bool sprint = false) =>
            new PlayerInputState(new Vector2(x, y), Vector2.zero, sprint, false);

        private void CreateGround()
        {
            var ground = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "TestGround";
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
        }

        private (PlayerController player, ScriptedPlayerInput input) CreatePlayer(Vector3 position)
        {
            var go = Track(new GameObject("TestPlayer"));
            go.transform.position = position;
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.05f;
            var player = go.AddComponent<PlayerController>();
            var input = new ScriptedPlayerInput();
            player.SetInput(input);
            Physics.SyncTransforms();
            return (player, input);
        }

        private GameObject Track(GameObject go)
        {
            _created.Add(go);
            return go;
        }
    }
}
