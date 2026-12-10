using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace LanguageQuest.Client.NPC
{
    /// <summary>
    /// An NPC in the scene. Only the stable <see cref="NpcCode"/> is stored here; name, role and dialogue come
    /// from the backend (GET /api/v1/npcs) so content stays data-driven.
    /// Active NPCs register themselves so the player's interactor can find them without physics queries.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NpcCharacter : MonoBehaviour
    {
        [NoAutoStaticsCleanup] private static readonly List<NpcCharacter> ActiveList = new List<NpcCharacter>();

        [Tooltip("Backend Npcs.NpcCode, e.g. BARISTA.")]
        [SerializeField] private string npcCode = "";

        [Tooltip("Shown until the backend name is loaded, and when offline.")]
        [SerializeField] private string fallbackName = "";

        [Tooltip("Optional: force a dialogue code instead of the NPC's default from the backend.")]
        [SerializeField] private string dialogueCodeOverride = "";

        [Tooltip("Head height for prompts and look-at, relative to the NPC's position.")]
        [SerializeField] private float headHeight = 1.6f;

        public static IReadOnlyList<NpcCharacter> Active => ActiveList;

        public string NpcCode => npcCode;
        public string DialogueCodeOverride => dialogueCodeOverride;
        public Vector3 HeadPosition => transform.position + Vector3.up * headHeight;

        /// <summary>Name from the backend once known; otherwise the fallback.</summary>
        public string DisplayName { get; private set; }

        public void Configure(string code, string fallback)
        {
            npcCode = code;
            fallbackName = fallback;
            DisplayName = fallback;
        }

        public void SetDisplayName(string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) DisplayName = value;
        }

        private void Awake()
        {
            if (string.IsNullOrEmpty(DisplayName)) DisplayName = string.IsNullOrEmpty(fallbackName) ? npcCode : fallbackName;
        }

        private void OnEnable()
        {
            if (!ActiveList.Contains(this)) ActiveList.Add(this);
        }

        private void OnDisable() => ActiveList.Remove(this);

        /// <summary>Turns to face a point on the ground plane (called when a conversation starts).</summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }
    }
}
