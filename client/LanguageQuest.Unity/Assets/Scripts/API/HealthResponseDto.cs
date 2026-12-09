using System;

namespace LanguageQuest.Client.Api
{
    // Mirrors LanguageQuest.Api.Health.HealthResponse. Field names match the camelCase JSON
    // because JsonUtility maps public fields by exact name.
    [Serializable]
    public sealed class HealthResponseDto
    {
        public string status;
        public double totalDurationMs;
        public string checkedAtUtc;
        public HealthCheckEntryDto[] checks;
    }

    [Serializable]
    public sealed class HealthCheckEntryDto
    {
        public string name;
        public string status;
        public double durationMs;
        public string description;
    }
}
