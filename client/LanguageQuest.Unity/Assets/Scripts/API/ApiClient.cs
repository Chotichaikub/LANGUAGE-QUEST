using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LanguageQuest.Client.Api
{
    /// <summary>
    /// Minimal HTTPS JSON client for the Language Quest backend (coroutine based).
    /// Unity talks to the backend only through this REST API, never to SQL Server.
    /// When <see cref="AuthSession"/> holds a valid token it is sent as "Authorization: Bearer ...".
    /// </summary>
    public sealed class ApiClient
    {
        private readonly ApiClientSettings _settings;

        public ApiClient(ApiClientSettings settings)
        {
            _settings = settings != null ? settings : throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>GET a JSON resource. Non-2xx responses are failures; the body is kept in RawBody.</summary>
        public IEnumerator GetJson<T>(string relativePath, Action<ApiResult<T>> onComplete) where T : class =>
            Send("GET", relativePath, null, onComplete, null);

        /// <summary>GET a JSON array into a wrapper class with a public <c>items</c> array field (see <see cref="ApiJson"/>).</summary>
        public IEnumerator GetJsonArray<TWrapper>(string relativePath, Action<ApiResult<TWrapper>> onComplete) where TWrapper : class =>
            Send("GET", relativePath, null, onComplete, ApiJson.WrapArray);

        /// <summary>POST <paramref name="body"/> (serialized with JsonUtility; null = empty body) and read a JSON response.</summary>
        public IEnumerator PostJson<T>(string relativePath, object body, Action<ApiResult<T>> onComplete) where T : class =>
            Send("POST", relativePath, body == null ? null : JsonUtility.ToJson(body), onComplete, null);

        private IEnumerator Send<T>(string method, string relativePath, string jsonBody,
            Action<ApiResult<T>> onComplete, Func<string, string> transformBody) where T : class
        {
            if (onComplete == null) throw new ArgumentNullException(nameof(onComplete));

            string url = null;
            string urlError = null;
            try
            {
                url = ApiUrlBuilder.Build(_settings.BaseUrl, relativePath, _settings.AllowInsecureLoopback);
            }
            catch (ArgumentException ex)
            {
                urlError = ex.Message;
            }

            if (urlError != null)
            {
                onComplete(ApiResult<T>.Fail(0, urlError));
                yield break;
            }

            for (int attempt = 1; ; attempt++)
            {
                long status;
                string body;
                string error;
                bool success;
                using (var request = new UnityWebRequest(url, method))
                {
                    request.downloadHandler = new DownloadHandlerBuffer();
                    if (jsonBody != null)
                    {
                        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                        request.SetRequestHeader("Content-Type", "application/json");
                    }
                    request.timeout = _settings.TimeoutSeconds;
                    request.SetRequestHeader("Accept", "application/json");
                    if (AuthSession.IsLoggedIn) request.SetRequestHeader("Authorization", "Bearer " + AuthSession.AccessToken);

                    yield return request.SendWebRequest();

                    status = request.responseCode;
                    body = request.downloadHandler != null ? request.downloadHandler.text : null;
                    error = request.error;
                    success = request.result == UnityWebRequest.Result.Success;
                }

                if (!success)
                {
                    if (ApiRetryPolicy.ShouldRetry(method, status, attempt))
                    {
                        // Network interruption: one more try after a short pause (GET only, see ApiRetryPolicy).
                        Debug.LogWarning("[API] " + method + " " + relativePath + " failed (" + status + " " + error + "), retrying once.");
                        yield return new WaitForSecondsRealtime(ApiRetryPolicy.DelaySeconds);
                        continue;
                    }

                    onComplete(ApiResult<T>.Fail(status, error, body));
                    yield break;
                }

                T data = null;
                string parseError = null;
                try
                {
                    data = JsonUtility.FromJson<T>(transformBody != null ? transformBody(body) : body);
                }
                catch (ArgumentException ex)
                {
                    parseError = "Invalid JSON from " + url + ": " + ex.Message;
                }

                onComplete(parseError == null
                    ? ApiResult<T>.Ok(status, data, body)
                    : ApiResult<T>.Fail(status, parseError, body));
                yield break;
            }
        }

        /// <summary>Reads the RFC 7807 problem (title/code/status) from a failed response body, or null.</summary>
        public static ProblemData ReadProblem(string body)
        {
            if (string.IsNullOrEmpty(body) || body.TrimStart().Length == 0 || body.TrimStart()[0] != '{') return null;
            try
            {
                return JsonUtility.FromJson<ProblemData>(body);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
