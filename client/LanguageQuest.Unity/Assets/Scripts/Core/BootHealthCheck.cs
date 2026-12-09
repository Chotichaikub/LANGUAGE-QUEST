using System.Collections;
using LanguageQuest.Client.Api;
using UnityEngine;

namespace LanguageQuest.Client.Core
{
    /// <summary>
    /// Phase 1 Boot scene component: calls the backend health endpoints on Play and shows the
    /// result on screen and in the Console. Proves Unity → HTTPS → ASP.NET Core connectivity.
    /// </summary>
    public sealed class BootHealthCheck : MonoBehaviour
    {
        public const string LivePath = "api/v1/health/live";
        public const string ReadyPath = "api/v1/health/ready";

        [SerializeField] private ApiClientSettings settings = null;

        private string _liveStatus = "Not checked";
        private string _readyStatus = "Not checked";
        private bool _running;

        public string LiveStatus => _liveStatus;
        public string ReadyStatus => _readyStatus;

        private void Start() => Run();

        public void Run()
        {
            if (_running) return;
            if (settings == null)
            {
                _liveStatus = _readyStatus = "ERROR: ApiClientSettings is not assigned";
                Debug.LogError("[Boot] " + _liveStatus, this);
                return;
            }
            StartCoroutine(CheckAll(new ApiClient(settings)));
        }

        private IEnumerator CheckAll(ApiClient client)
        {
            _running = true;
            _liveStatus = _readyStatus = "Checking...";

            yield return client.GetJson<HealthResponseDto>(LivePath, r => _liveStatus = Describe("live", r));
            yield return client.GetJson<HealthResponseDto>(ReadyPath, r => _readyStatus = Describe("ready", r));

            _running = false;
        }

        private string Describe(string name, ApiResult<HealthResponseDto> result)
        {
            string text;
            if (result.Success && result.Data != null)
            {
                text = "OK " + result.StatusCode + " - " + result.Data.status;
                Debug.Log("[Boot] health/" + name + ": " + text + " " + result.RawBody, this);
            }
            else
            {
                text = "FAILED " + result.StatusCode + " - " + result.Error;
                Debug.LogWarning("[Boot] health/" + name + ": " + text + " " + result.RawBody, this);
            }
            return text;
        }

        private void OnGUI()
        {
            const int width = 520;
            GUILayout.BeginArea(new Rect(16, 16, width, 160), GUI.skin.box);
            GUILayout.Label("Language Quest - Phase 1 Boot");
            GUILayout.Label("Backend: " + (settings != null ? settings.BaseUrl : "(no settings)"));
            GUILayout.Label("health/live : " + _liveStatus);
            GUILayout.Label("health/ready: " + _readyStatus);
            GUI.enabled = !_running;
            if (GUILayout.Button("Retry")) Run();
            GUI.enabled = true;
            GUILayout.EndArea();
        }
    }
}
