using LanguageQuest.Client.Player;
using LanguageQuest.Client.World;
using UnityEngine;

namespace LanguageQuest.Client.UI
{
    /// <summary>
    /// IMGUI overlay (MVP): version, controls help and live player state.
    /// Replaced by the real HUD (UI Toolkit) in a later phase.
    /// </summary>
    public sealed class ControlsHud : MonoBehaviour
    {
        [SerializeField] private PlayerController player = null;

        public void SetPlayer(PlayerController value) => player = value;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 380, 215), GUI.skin.box);
            GUILayout.Label("Language Quest " + Application.version + " (MVP)");
            GUILayout.Label("WASD / arrows: move    Shift: run    Mouse: look");
            GUILayout.Label("Click: capture mouse    Esc: release mouse    Gamepad supported");
            GUILayout.Label("Q: quest board    E: talk    F: free talk");
            GUILayout.Label("R: review words    P: progress    O: settings    M: travel");
            if (player != null)
            {
                Vector3 p = player.transform.position;
                GUILayout.Label("Here: " + WorldLayout.HereText(p.x, p.z));
                GUILayout.Label($"Speed {player.CurrentSpeed:0.0} m/s   Grounded {player.IsGrounded}   Pos ({p.x:0.0}, {p.y:0.0}, {p.z:0.0})");
            }
            GUILayout.EndArea();
        }
    }
}
