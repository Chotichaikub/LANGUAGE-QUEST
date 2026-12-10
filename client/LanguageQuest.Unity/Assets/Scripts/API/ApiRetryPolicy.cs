// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

namespace LanguageQuest.Client.Api
{
    /// <summary>
    /// Network-interruption handling (Phase 8, handoff §15): a GET that fails because the connection dropped
    /// (status 0) or the server is briefly unavailable (502/503/504) is tried once more after a short pause.
    /// POSTs are never retried automatically: the player sees the error and decides (no double actions).
    /// </summary>
    public static class ApiRetryPolicy
    {
        public const int MaxAttempts = 2;
        public const float DelaySeconds = 1.5f;

        public static bool ShouldRetry(string method, long status, int attempt) =>
            method == "GET"
            && attempt < MaxAttempts
            && (status == 0 || status == 502 || status == 503 || status == 504);
    }
}
