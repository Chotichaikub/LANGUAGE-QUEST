// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

namespace LanguageQuest.Client.Core
{
    public enum BootNextStep
    {
        /// <summary>Health checks still running.</summary>
        Wait,

        /// <summary>Backend live + ready: continue to the first gameplay scene automatically.</summary>
        ContinueAutomatically,

        /// <summary>Backend not (fully) reachable: show the problem, allow Retry or continuing offline.</summary>
        OfferRetryOrOffline,
    }

    /// <summary>Engine-independent Boot scene decision (tested under .NET in CI).</summary>
    public static class BootDecision
    {
        public static BootNextStep Decide(bool checksFinished, bool liveOk, bool readyOk)
        {
            if (!checksFinished) return BootNextStep.Wait;
            return liveOk && readyOk ? BootNextStep.ContinueAutomatically : BootNextStep.OfferRetryOrOffline;
        }
    }
}
