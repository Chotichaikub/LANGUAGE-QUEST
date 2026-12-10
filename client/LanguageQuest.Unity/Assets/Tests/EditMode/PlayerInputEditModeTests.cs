using System.Linq;
using LanguageQuest.Client.Core;
using LanguageQuest.Client.Player;
using NUnit.Framework;

namespace LanguageQuest.Client.Tests
{
    // The full math matrix runs under .NET in server/tests/LanguageQuest.Client.Tests; these are smoke tests in Unity.
    public class PlayerInputEditModeTests
    {
        [Test]
        public void Action_map_has_all_player_actions_with_keyboard_and_gamepad_bindings()
        {
            using (var actions = PlayerInputActions.Create())
            {
                Assert.AreEqual(PlayerInputActions.MapName, actions.Map.name);
                CollectionAssert.AreEquivalent(
                    new[] { "Move", "LookPointer", "LookStick", "Sprint", "Interact" },
                    actions.Map.actions.Select(a => a.name).ToArray());

                var movePaths = actions.Move.bindings.Select(b => b.path).ToArray();
                CollectionAssert.Contains(movePaths, "<Keyboard>/w");
                CollectionAssert.Contains(movePaths, "<Keyboard>/upArrow");
                CollectionAssert.Contains(movePaths, "<Gamepad>/leftStick");
                CollectionAssert.Contains(actions.LookPointer.bindings.Select(b => b.path).ToArray(), "<Mouse>/delta");
                CollectionAssert.Contains(actions.Sprint.bindings.Select(b => b.path).ToArray(), "<Keyboard>/leftShift");
                CollectionAssert.Contains(actions.Interact.bindings.Select(b => b.path).ToArray(), "<Keyboard>/e");
            }
        }

        [Test]
        public void Scripted_input_returns_what_was_set()
        {
            var input = new ScriptedPlayerInput { State = new PlayerInputState(new UnityEngine.Vector2(0f, 1f), UnityEngine.Vector2.zero, true, false) };
            Assert.AreEqual(1f, input.Read().Move.y);
            Assert.IsTrue(input.Read().Sprint);
        }

        [Test]
        public void Forward_input_with_camera_yaw_90_moves_along_positive_x()
        {
            (float x, float z) = MovementMath.CameraRelative(0f, 1f, 90f);
            Assert.AreEqual(1f, x, 1e-4f);
            Assert.AreEqual(0f, z, 1e-4f);
        }

        [Test]
        public void Boot_continues_only_when_live_and_ready()
        {
            Assert.AreEqual(BootNextStep.ContinueAutomatically, BootDecision.Decide(true, true, true));
            Assert.AreEqual(BootNextStep.OfferRetryOrOffline, BootDecision.Decide(true, true, false));
            Assert.AreEqual(BootNextStep.Wait, BootDecision.Decide(false, true, true));
        }
    }
}
