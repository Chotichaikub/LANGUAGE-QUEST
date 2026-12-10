using System.Collections;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LanguageQuest.Client.Core
{
    /// <summary>
    /// Boot scene: calls the backend health endpoints on Play, shows the result, then
    /// continues to the first gameplay scene (automatically when the backend is healthy,
    /// or via "Continue offline" when it is not). Proves Unity → HTTPS → ASP.NET Core connectivity.
    /// </summary>
    public sealed class BootHealthCheck : MonoBehaviour
    {
        public const string LivePath = "api/v1/health/live";
        public const string ReadyPath = "api/v1/health/ready";
        public const string DefaultNextScene = "Home_Test";

        [SerializeField] private ApiClientSettings settings = null;

        [Tooltip("Scene loaded after boot. Must be in Build Settings (menu Language Quest > Create Home Test Scene adds it).")]
        [SerializeField] private string nextScene = DefaultNextScene;

        [Tooltip("Load the next scene by itself when both health checks pass.")]
        [SerializeField] private bool autoContinueWhenHealthy = true;

        [Min(0f)] [SerializeField] private float autoContinueDelaySeconds = 0.75f;

        [Tooltip("Optional login screen shown before the next scene when the backend is healthy (Phase 5).")]
        [SerializeField] private LoginPanel loginPanel = null;

        private string _liveStatus = "Not checked";
        private string _readyStatus = "Not checked";
        private string _sceneStatus = "";
        private bool _running;
        private bool _finished;
        private bool _liveOk;
        private bool _readyOk;

        public string LiveStatus => _liveStatus;
        public string ReadyStatus => _readyStatus;
        public BootNextStep NextStep => BootDecision.Decide(_finished, _liveOk, _readyOk);

        private void Start() => Run();

        public void Run()
        {
            if (_running) return;
            if (settings == null)
            {
                _liveStatus = _readyStatus = "ERROR: ApiClientSettings is not assigned";
                _finished = true;
                _liveOk = _readyOk = false;
                Debug.LogError("[Boot] " + _liveStatus, this);
                return;
            }
            StartCoroutine(CheckAll(new ApiClient(settings)));
        }

        private IEnumerator CheckAll(ApiClient client)
        {
            _running = true;
            _finished = false;
            _liveOk = _readyOk = false;
            _liveStatus = _readyStatus = "Checking...";

            yield return client.GetJson<HealthResponseDto>(LivePath, r => _liveStatus = Describe("live", r, out _liveOk));
            yield return client.GetJson<HealthResponseDto>(ReadyPath, r => _readyStatus = Describe("ready", r, out _readyOk));

            _running = false;
            _finished = true;

            if (NextStep == BootNextStep.ContinueAutomatically && autoContinueWhenHealthy)
            {
                yield return new WaitForSeconds(autoContinueDelaySeconds);
                ContinueOnline();
            }
        }

        private string Describe(string name, ApiResult<HealthResponseDto> result, out bool ok)
        {
            string text;
            ok = result.Success && result.Data != null;
            if (ok)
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

        /// <summary>Backend is ready: sign in first (unless already signed in), then load the next scene.</summary>
        public void ContinueOnline()
        {
            if (loginPanel != null && !AuthSession.IsLoggedIn) loginPanel.Show(LoadNextScene);
            else LoadNextScene();
        }

        public void LoadNextScene()
        {
            if (string.IsNullOrWhiteSpace(nextScene))
            {
                _sceneStatus = "No next scene configured.";
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                _sceneStatus = "Scene '" + nextScene + "' is not in Build Settings. Run Language Quest > Create Home Test Scene.";
                Debug.LogError("[Boot] " + _sceneStatus, this);
                return;
            }
            SceneManager.LoadScene(nextScene);
        }

        private void OnGUI()
        {
            if (loginPanel != null && loginPanel.IsVisible) return; // the login screen replaces this overlay

            const int width = 560;
            GUILayout.BeginArea(new Rect(16, 16, width, 190), GUI.skin.box);
            GUILayout.Label("Language Quest - Boot");
            GUILayout.Label("Backend: " + (settings != null ? settings.BaseUrl : "(no settings)"));
            GUILayout.Label("health/live : " + _liveStatus);
            GUILayout.Label("health/ready: " + _readyStatus);

            switch (NextStep)
            {
                case BootNextStep.ContinueAutomatically:
                    GUILayout.Label(autoContinueWhenHealthy ? "Backend ready - loading " + nextScene + "..." : "Backend ready.");
                    break;
                case BootNextStep.OfferRetryOrOffline:
                    GUILayout.Label("Backend not ready. Retry, or continue offline (online features disabled).");
                    break;
            }
            if (_sceneStatus.Length > 0) GUILayout.Label(_sceneStatus);

            GUILayout.BeginHorizontal();
            GUI.enabled = !_running;
            if (GUILayout.Button("Retry")) Run();
            GUI.enabled = _finished;
            if (GUILayout.Button(NextStep == BootNextStep.ContinueAutomatically ? "Continue" : "Continue offline"))
            {
                if (NextStep == BootNextStep.ContinueAutomatically) ContinueOnline();
                else LoadNextScene();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
