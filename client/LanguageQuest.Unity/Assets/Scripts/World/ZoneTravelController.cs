using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.World
{
    /// <summary>
    /// M = fast travel (MVP2 world): pick a zone and the player is moved to its sign post on the road.
    /// Works only when no conversation is open. Zones and their spawn points come from <see cref="WorldLayout"/>.
    /// </summary>
    public sealed class ZoneTravelController : MonoBehaviour
    {
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private CharacterController player = null;

        private void Update()
        {
            if (dialogue == null || player == null || dialogue.IsInConversation) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame) Open();
        }

        public void Open()
        {
            if (dialogue == null || !dialogue.OpenSystemConversation("เดินทาง")) return;
            var here = WorldLayout.ZoneAt(player.transform.position.x, player.transform.position.z);
            var choices = new string[WorldLayout.Zones.Count];
            for (int i = 0; i < choices.Length; i++)
            {
                var zone = WorldLayout.Zones[i];
                choices[i] = WorldLayout.TravelLabel(zone) + (here != null && here.Code == zone.Code ? "  ← อยู่ที่นี่" : "");
            }

            dialogue.ShowScreen(new DialogueView
            {
                Speaker = "เดินทาง (M)",
                Line = "Where do you want to go?",
                Translation = "เลือกโซนที่จะไป (กดเลขหรือคลิก) · Esc เพื่อยกเลิก",
                ShowTranslation = true,
                Choices = choices,
                ContinueLabel = "ยกเลิก",
            }, new ScreenHandlers { OnChoice = Travel, OnContinue = dialogue.EndConversation });
        }

        private void Travel(int index)
        {
            dialogue.EndConversation();
            if (index < 0 || index >= WorldLayout.Zones.Count) return;
            var zone = WorldLayout.Zones[index];
            // A CharacterController overrides transform changes while enabled.
            player.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(zone.SpawnX, 0.05f, zone.SpawnZ), player.transform.rotation);
            player.enabled = true;
        }
    }
}
