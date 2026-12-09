using System;
using LanguageQuest.Client.Api;
using NUnit.Framework;

namespace LanguageQuest.Client.Tests
{
    // Smoke tests inside Unity (Window > General > Test Runner > EditMode).
    // The full matrix runs under .NET in server/tests/LanguageQuest.Client.Tests.
    public class ApiUrlBuilderEditModeTests
    {
        [Test]
        public void Builds_https_url()
        {
            Assert.AreEqual("https://localhost:7250/api/v1/health/live",
                ApiUrlBuilder.Build("https://localhost:7250/", "/api/v1/health/live", false));
        }

        [Test]
        public void Rejects_plain_http_by_default()
        {
            Assert.Throws<ArgumentException>(() =>
                ApiUrlBuilder.Build("http://localhost:5250", "api/v1/health/live", false));
        }
    }
}
