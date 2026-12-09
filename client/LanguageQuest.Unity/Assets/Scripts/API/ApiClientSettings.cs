using UnityEngine;

namespace LanguageQuest.Client.Api
{
    /// <summary>
    /// Backend connection settings. Contains no secrets: AI/provider keys live only on the server.
    /// Create via Assets > Create > Language Quest > API Client Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "ApiClientSettings", menuName = "Language Quest/API Client Settings")]
    public sealed class ApiClientSettings : ScriptableObject
    {
        [Tooltip("Backend base URL. Must be HTTPS (e.g. https://localhost:7250 for local development).")]
        [SerializeField] private string baseUrl = "https://localhost:7250";

        [Tooltip("Request timeout in seconds.")]
        [Range(1, 60)]
        [SerializeField] private int timeoutSeconds = 10;

        [Tooltip("EDITOR ONLY fallback: allow http://localhost if the dev HTTPS certificate is not trusted. Ignored in player builds.")]
        [SerializeField] private bool allowInsecureLoopbackInEditor = false;

        public string BaseUrl => baseUrl;
        public int TimeoutSeconds => timeoutSeconds;

        /// <summary>True only inside the Unity Editor and only when explicitly enabled.</summary>
        public bool AllowInsecureLoopback => Application.isEditor && allowInsecureLoopbackInEditor;
    }
}
