using LanguageQuest.Client.Core;

namespace LanguageQuest.Client.Tests;

public sealed class BootDecisionTests
{
    [Theory]
    [InlineData(false, true, true, BootNextStep.Wait)]
    [InlineData(true, true, true, BootNextStep.ContinueAutomatically)]
    [InlineData(true, true, false, BootNextStep.OfferRetryOrOffline)]
    [InlineData(true, false, true, BootNextStep.OfferRetryOrOffline)]
    [InlineData(true, false, false, BootNextStep.OfferRetryOrOffline)]
    public void Decides_next_step(bool finished, bool live, bool ready, BootNextStep expected) =>
        Assert.Equal(expected, BootDecision.Decide(finished, live, ready));
}
