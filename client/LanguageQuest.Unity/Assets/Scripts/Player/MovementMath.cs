// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// Engine-independent movement math (no UnityEngine references) so it is unit-tested under .NET in CI
    /// (server/tests/LanguageQuest.Client.Tests) as well as inside Unity.
    /// Conventions follow Unity: Y is up, yaw is degrees clockwise around Y when seen from above,
    /// yaw 0 looks along +Z, input X = right, input Y = forward.
    /// </summary>
    public static class MovementMath
    {
        /// <summary>Stick/keyboard magnitude below this is treated as no input.</summary>
        public const float DeadZone = 0.1f;

        /// <summary>Lowest vertical speed (m/s) while falling.</summary>
        public const float TerminalVelocity = -50f;

        /// <summary>Small downward speed kept while grounded so the controller stays snapped to slopes/steps.</summary>
        public const float GroundedStickVelocity = -2f;

        /// <summary>
        /// Converts 2D input into a world-space XZ direction relative to the camera yaw.
        /// The result has length 0 (inside the dead zone) up to 1 (diagonals are normalised).
        /// </summary>
        public static (float X, float Z) CameraRelative(float inputX, float inputY, float yawDegrees)
        {
            if (float.IsNaN(inputX) || float.IsNaN(inputY) || float.IsNaN(yawDegrees)) return (0f, 0f);

            float magnitude = (float)Math.Sqrt(inputX * inputX + inputY * inputY);
            if (magnitude < DeadZone) return (0f, 0f);
            if (magnitude > 1f)
            {
                inputX /= magnitude;
                inputY /= magnitude;
            }

            double radians = yawDegrees * Math.PI / 180.0;
            float sin = (float)Math.Sin(radians);
            float cos = (float)Math.Cos(radians);

            // Rotating around +Y by yaw: right (1,0,0) -> (cos, 0, -sin), forward (0,0,1) -> (sin, 0, cos).
            float x = inputX * cos + inputY * sin;
            float z = -inputX * sin + inputY * cos;
            return (x, z);
        }

        /// <summary>Target ground speed for an input strength in [0,1].</summary>
        public static float TargetSpeed(float inputMagnitude, bool sprint, float walkSpeed, float runSpeed)
        {
            float strength = Clamp01(inputMagnitude);
            return strength * (sprint ? Math.Max(walkSpeed, runSpeed) : walkSpeed);
        }

        /// <summary>Moves <paramref name="current"/> towards <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static float Approach(float current, float target, float maxDelta)
        {
            if (maxDelta <= 0f) return current;
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        /// <summary>
        /// Next vertical velocity. Grounded and not rising: stick to the ground.
        /// Otherwise apply gravity (negative, m/s²) and clamp to <see cref="TerminalVelocity"/>.
        /// </summary>
        public static float NextVerticalVelocity(float current, bool grounded, float gravity, float deltaTime)
        {
            if (grounded && current <= 0f) return GroundedStickVelocity;
            float next = current + gravity * deltaTime;
            return next < TerminalVelocity ? TerminalVelocity : next;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
