using LanguageQuest.Client.NPC;

namespace LanguageQuest.Client.Tests;

public sealed class InteractionMathTests
{
    [Theory]
    [InlineData(0f, 2f, 0f, 1f, true)]      // straight ahead, 2 m
    [InlineData(0f, 3f, 0f, 1f, false)]     // too far
    [InlineData(0f, -1f, 0f, 1f, false)]    // behind
    [InlineData(1.5f, 1.5f, 0f, 1f, true)]  // 45° to the right, ~2.1 m
    [InlineData(2f, 0.2f, 0f, 1f, false)]   // ~84° to the side: outside the 70° cone
    [InlineData(0f, 0f, 0f, 1f, true)]      // standing on top of each other
    [InlineData(0f, 1f, 0f, 0f, false)]     // no facing direction
    public void Decides_whether_the_npc_can_be_talked_to(float dx, float dz, float fx, float fz, bool expected) =>
        Assert.Equal(expected, InteractionMath.TryScore(dx, dz, fx, fz, maxDistance: 2.5f, maxAngleDegrees: 70f, out _));

    [Fact]
    public void Closer_and_more_in_front_scores_better()
    {
        InteractionMath.TryScore(0f, 1f, 0f, 1f, 2.5f, 70f, out float nearFront);
        InteractionMath.TryScore(0f, 2f, 0f, 1f, 2.5f, 70f, out float farFront);
        InteractionMath.TryScore(1.4f, 1.4f, 0f, 1f, 2.5f, 70f, out float sideSameDistance);
        InteractionMath.TryScore(0f, 1.98f, 0f, 1f, 2.5f, 70f, out float frontSameDistance);

        Assert.True(nearFront < farFront);
        Assert.True(frontSameDistance < sideSameDistance);
    }

    [Fact]
    public void Facing_vector_does_not_need_to_be_normalised()
    {
        Assert.True(InteractionMath.TryScore(0f, 2f, 0f, 10f, 2.5f, 70f, out float a));
        Assert.True(InteractionMath.TryScore(0f, 2f, 0f, 1f, 2.5f, 70f, out float b));
        Assert.Equal(b, a, 1e-4f);
    }
}
