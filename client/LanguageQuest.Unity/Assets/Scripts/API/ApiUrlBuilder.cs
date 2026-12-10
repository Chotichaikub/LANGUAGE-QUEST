// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

// Engine-independent: no UnityEngine references, so it is also compiled and unit-tested
// under .NET by server/tests/LanguageQuest.Client.Tests. Keep it C# 9 compatible (Unity).
#nullable disable
using System;

namespace LanguageQuest.Client.Api
{
    /// <summary>Builds absolute API URLs and enforces HTTPS.</summary>
    public static class ApiUrlBuilder
    {
        /// <param name="baseUrl">e.g. https://localhost:7250 or https://api.example.com/gateway</param>
        /// <param name="relativePath">e.g. api/v1/health/live (optionally with ?query)</param>
        /// <param name="allowInsecureLoopback">
        /// When true, plain http is accepted for loopback hosts only (localhost / 127.0.0.1 / ::1).
        /// Intended for the Unity Editor during local development; never for builds.
        /// </param>
        public static string Build(string baseUrl, string relativePath, bool allowInsecureLoopback)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("Base URL is required.", nameof(baseUrl));

            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var baseUri))
                throw new ArgumentException("Base URL must be an absolute URL: " + baseUrl, nameof(baseUrl));

            var isHttps = baseUri.Scheme == Uri.UriSchemeHttps;
            var isAllowedHttp = baseUri.Scheme == Uri.UriSchemeHttp && allowInsecureLoopback && baseUri.IsLoopback;
            if (!isHttps && !isAllowedHttp)
                throw new ArgumentException("Base URL must use HTTPS: " + baseUrl, nameof(baseUrl));

            if (baseUri.Query.Length > 0 || baseUri.Fragment.Length > 0)
                throw new ArgumentException("Base URL must not contain a query or fragment.", nameof(baseUrl));

            if (string.IsNullOrWhiteSpace(relativePath))
                throw new ArgumentException("Relative path is required.", nameof(relativePath));

            var path = relativePath.Trim();
            if (path.StartsWith("//", StringComparison.Ordinal) || path.Contains("://") || path.Contains("#"))
                throw new ArgumentException("Path must be relative and without a fragment: " + relativePath, nameof(relativePath));

            var query = string.Empty;
            var queryStart = path.IndexOf('?');
            if (queryStart >= 0)
            {
                query = path.Substring(queryStart + 1);
                path = path.Substring(0, queryStart);
            }

            var builder = new UriBuilder(baseUri)
            {
                Path = baseUri.AbsolutePath.TrimEnd('/') + "/" + path.TrimStart('/'),
                Query = query,
            };
            return builder.Uri.AbsoluteUri;
        }
    }
}
