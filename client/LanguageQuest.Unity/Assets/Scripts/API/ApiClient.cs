using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace LanguageQuest.Client.Api
{
    /// <summary>
    /// Minimal HTTPS JSON client for the Language Quest backend (coroutine based).
    /// Unity talks to the backend only through this REST API, never to SQL Server.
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
            GetJson(relativePath, onComplete, null);

        /// <summary>GET a JSON array into a wrapper class with a public <c>items</c> array field (see <see cref="ApiJson"/>).</summary>
        public IEnumerator GetJsonArray<TWrapper>(string relativePath, Action<ApiResult<TWrapper>> onComplete) where TWrapper : class =>
            GetJson(relativePath, onComplete, ApiJson.WrapArray);

        private IEnumerator GetJson<T>(string relativePath, Action<ApiResult<T>> onComplete, Func<string, string> transformBody) where T : class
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

            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = _settings.TimeoutSeconds;
                request.SetRequestHeader("Accept", "application/json");

                yield return request.SendWebRequest();

                var status = request.responseCode;
                var body = request.downloadHandler != null ? request.downloadHandler.text : null;

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onComplete(ApiResult<T>.Fail(status, request.error, body));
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
            }
        }
    }
}
