// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;

namespace LanguageQuest.Client.NPC
{
    /// <summary>
    /// Engine-independent rule for "can the player talk to this NPC?" (tested under .NET in CI):
    /// the NPC must be within <c>maxDistance</c> on the ground plane and inside a cone of <c>maxAngleDegrees</c>
    /// around the player's facing. Lower score = better target (closer and more in front).
    /// </summary>
    public static class InteractionMath
    {
        public static bool TryScore(float dx, float dz, float forwardX, float forwardZ,
            float maxDistance, float maxAngleDegrees, out float score)
        {
            score = float.PositiveInfinity;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (float.IsNaN(distance) || distance > maxDistance) return false;
            if (distance < 0.01f)
            {
                score = 0f;
                return true;
            }

            float forwardLength = (float)Math.Sqrt(forwardX * forwardX + forwardZ * forwardZ);
            if (forwardLength < 1e-4f) return false;

            float dot = (dx * forwardX + dz * forwardZ) / (distance * forwardLength);
            float minDot = (float)Math.Cos(maxAngleDegrees * Math.PI / 180.0);
            if (dot < minDot - 1e-5f) return false;

            // Distance matters most; facing breaks ties (dot 1 = straight ahead).
            score = distance * (2f - dot);
            return true;
        }
    }
}
