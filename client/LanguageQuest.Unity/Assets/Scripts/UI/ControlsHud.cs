using LanguageQuest.Client.Player;
using UnityEngine;

namespace LanguageQuest.Client.UI
{
    /// <summary>
    /// Temporary IMGUI overlay for the Phase 3 test environment: controls help and live player state.
    /// Replaced by the real HUD (UI Toolkit) in a later phase.
    /// </summary>
    public sealed class ControlsHud : MonoBehaviour
    {
        [SerializeField] private PlayerController player = null;

        public void SetPlayer(PlayerController value) => player = value;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 380, 170), GUI.skin.box);
            GUILayout.Label("Language Quest - Phase 3 test environment");
            GUILayout.Label("WASD / arrows: move    Shift: run    Mouse: look");
            GUILayout.Label("Click: capture mouse    Esc: release mouse    Gamepad supported");
            GUILayout.Label("E: talk    F: free talk    R: review words    P: progress    O: settings");
            if (player != null)
            {
                Vector3 p = player.transform.position;
                GUILayout.Label($"Speed {player.CurrentSpeed:0.0} m/s   Grounded {player.IsGrounded}   Pos ({p.x:0.0}, {p.y:0.0}, {p.z:0.0})");
            }
            GUILayout.EndArea();
        }
    }
}
