using UnityEngine;

namespace LanguageQuest.Client.World
{
    /// <summary>
    /// Marks an area of a scene as a backend Location (Locations.LocationCode, e.g. CITY_COFFEE_SHOP).
    /// Phase 3 only places it; interaction detection uses it from Phase 4. Content stays data-driven:
    /// the scene stores the code, the backend owns names, quests and NPCs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocationMarker : MonoBehaviour
    {
        [SerializeField] private string locationCode = "";
        [SerializeField] private string debugLabel = "";

        public string LocationCode => locationCode;
        public string DebugLabel => string.IsNullOrEmpty(debugLabel) ? locationCode : debugLabel;

        public void Configure(string code, string label)
        {
            locationCode = code;
            debugLabel = label;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
