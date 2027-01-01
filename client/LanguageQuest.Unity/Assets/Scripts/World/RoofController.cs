using System.Collections.Generic;
using UnityEngine;

namespace LanguageQuest.Client.World
{
    /// <summary>
    /// Hides the roof of the building the player is in, so the third-person camera can see inside.
    /// Which building the player is in comes from <see cref="WorldLayout.LocationAt"/> (same data as the HUD).
    /// </summary>
    public sealed class RoofController : MonoBehaviour
    {
        [SerializeField] private Transform player = null;
        [SerializeField] private List<string> locationCodes = new List<string>();
        [SerializeField] private List<Renderer> roofs = new List<Renderer>();

        private string _inside = "";

        public void Add(string locationCode, Renderer roof)
        {
            locationCodes.Add(locationCode);
            roofs.Add(roof);
        }

        private void LateUpdate()
        {
            if (player == null) return;
            var here = WorldLayout.LocationAt(player.position.x, player.position.z);
            string code = here != null ? here.Code : "";
            if (code == _inside) return;
            _inside = code;
            for (int i = 0; i < roofs.Count && i < locationCodes.Count; i++)
            {
                if (roofs[i] != null) roofs[i].enabled = locationCodes[i] != code;
            }
        }
    }
}
