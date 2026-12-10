using LanguageQuest.Client.Player;

namespace LanguageQuest.Client.Tests;

public sealed class MovementMathTests
{
    private const float Tolerance = 1e-4f;

    [Theory]
    [InlineData(0f, 1f, 0f, 0f, 1f)]     // forward, camera looking +Z
    [InlineData(1f, 0f, 0f, 1f, 0f)]     // right
    [InlineData(0f, 1f, 90f, 1f, 0f)]    // forward, camera yaw 90 -> +X
    [InlineData(0f, 1f, 180f, 0f, -1f)]  // forward, camera turned around
    [InlineData(1f, 0f, 90f, 0f, -1f)]   // right, camera yaw 90 -> -Z
    [InlineData(0f, -1f, -90f, 1f, 0f)]  // back, camera yaw -90 -> +X
    public void Camera_relative_direction(float inX, float inY, float yaw, float expectedX, float expectedZ)
    {
        var (x, z) = MovementMath.CameraRelative(inX, inY, yaw);
        Assert.Equal(expectedX, x, Tolerance);
        Assert.Equal(expectedZ, z, Tolerance);
    }

    [Fact]
    public void Diagonal_input_is_normalised()
    {
        var (x, z) = MovementMath.CameraRelative(1f, 1f, 0f);
        Assert.Equal(1f, MathF.Sqrt(x * x + z * z), Tolerance);
    }

    [Fact]
    public void Partial_stick_keeps_its_strength()
    {
        var (x, z) = MovementMath.CameraRelative(0f, 0.5f, 37f);
        Assert.Equal(0.5f, MathF.Sqrt(x * x + z * z), Tolerance);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.05f, 0.05f)]
    [InlineData(float.NaN, 1f)]
    public void Dead_zone_and_invalid_input_give_no_movement(float inX, float inY)
    {
        Assert.Equal((0f, 0f), MovementMath.CameraRelative(inX, inY, 0f));
    }

    [Theory]
    [InlineData(1f, false, 3.5f)]
    [InlineData(1f, true, 6.5f)]
    [InlineData(0.5f, false, 1.75f)]
    [InlineData(2f, false, 3.5f)]   // clamped to full strength
    [InlineData(-1f, true, 0f)]
    public void Target_speed(float strength, bool sprint, float expected) =>
        Assert.Equal(expected, MovementMath.TargetSpeed(strength, sprint, 3.5f, 6.5f), Tolerance);

    [Fact]
    public void Sprint_is_never_slower_than_walking_even_if_misconfigured() =>
        Assert.Equal(3.5f, MovementMath.TargetSpeed(1f, true, 3.5f, 2f), Tolerance);

    [Theory]
    [InlineData(0f, 3.5f, 1f, 1f)]
    [InlineData(3f, 3.5f, 1f, 3.5f)]   // does not overshoot
    [InlineData(3.5f, 0f, 1f, 2.5f)]
    [InlineData(2f, 5f, 0f, 2f)]       // no time passed
    public void Approach(float current, float target, float maxDelta, float expected) =>
        Assert.Equal(expected, MovementMath.Approach(current, target, maxDelta), Tolerance);

    [Fact]
    public void Grounded_player_sticks_to_the_ground() =>
        Assert.Equal(MovementMath.GroundedStickVelocity, MovementMath.NextVerticalVelocity(-10f, true, -20f, 0.016f));

    [Fact]
    public void Airborne_player_accelerates_downwards() =>
        Assert.Equal(-0.4f, MovementMath.NextVerticalVelocity(0f, false, -20f, 0.02f), Tolerance);

    [Fact]
    public void Rising_player_is_not_snapped_even_if_grounded() =>
        Assert.Equal(4.6f, MovementMath.NextVerticalVelocity(5f, true, -20f, 0.02f), Tolerance);

    [Fact]
    public void Falling_speed_is_capped() =>
        Assert.Equal(MovementMath.TerminalVelocity, MovementMath.NextVerticalVelocity(-49.9f, false, -20f, 1f));
}

public sealed class CameraMathTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(190f, -170f)]
    [InlineData(-190f, 170f)]
    [InlineData(540f, 180f)]
    [InlineData(-180f, 180f)]
    [InlineData(float.NaN, 0f)]
    public void Wraps_angles(float input, float expected) =>
        Assert.Equal(expected, CameraMath.WrapAngle(input), 1e-3f);

    [Theory]
    [InlineData(100f, 70f)]
    [InlineData(-100f, -30f)]
    [InlineData(10f, 10f)]
    [InlineData(float.NaN, 0f)]
    public void Clamps_pitch(float input, float expected) =>
        Assert.Equal(expected, CameraMath.ClampPitch(input, -30f, 70f), 1e-3f);

    [Fact]
    public void Clamp_accepts_swapped_limits() =>
        Assert.Equal(70f, CameraMath.ClampPitch(100f, 70f, -30f), 1e-3f);

    [Theory]
    [InlineData(4.5f, float.PositiveInfinity, 0.6f, 4.5f)] // nothing hit
    [InlineData(4.5f, 2f, 0.6f, 2f)]                       // wall at 2 m
    [InlineData(4.5f, 0.1f, 0.6f, 0.6f)]                   // never closer than the minimum
    [InlineData(4.5f, 9f, 0.6f, 4.5f)]                     // hit beyond the desired distance
    public void Resolves_distance(float desired, float hit, float min, float expected) =>
        Assert.Equal(expected, CameraMath.ResolveDistance(desired, hit, min), 1e-4f);
}
