// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

namespace LanguageQuest.Client.Player
{
    /// <summary>Engine-independent orbit-camera angle helpers (tested under .NET in CI).</summary>
    public static class CameraMath
    {
        /// <summary>Wraps an angle in degrees into the range (-180, 180].</summary>
        public static float WrapAngle(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees)) return 0f;
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            else if (degrees <= -180f) degrees += 360f;
            return degrees;
        }

        /// <summary>Clamps pitch (degrees, positive = looking down) into [min, max]; NaN becomes 0 clamped.</summary>
        public static float ClampPitch(float pitch, float min, float max)
        {
            if (min > max) (min, max) = (max, min);
            if (float.IsNaN(pitch)) pitch = 0f;
            return pitch < min ? min : pitch > max ? max : pitch;
        }

        /// <summary>
        /// Camera distance after collision: the nearest sphere-cast hit if it is closer than desired,
        /// but never closer than <paramref name="minDistance"/>.
        /// </summary>
        public static float ResolveDistance(float desired, float nearestHit, float minDistance)
        {
            if (desired < minDistance) return desired;
            float d = nearestHit < desired ? nearestHit : desired;
            return d < minDistance ? minDistance : d;
        }
    }
}
