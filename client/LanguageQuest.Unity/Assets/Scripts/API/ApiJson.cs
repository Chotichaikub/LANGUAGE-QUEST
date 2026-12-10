// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

namespace LanguageQuest.Client.Api
{
    /// <summary>
    /// JsonUtility cannot read a top-level JSON array. The API returns arrays for list endpoints,
    /// so the client wraps them as {"items": [...]} and reads them into a small wrapper class.
    /// Engine-independent (tested under .NET in CI).
    /// </summary>
    public static class ApiJson
    {
        public static string WrapArray(string body)
        {
            string trimmed = body == null ? string.Empty : body.Trim();
            if (trimmed.Length == 0) return "{\"items\":[]}";
            return trimmed[0] == '[' ? "{\"items\":" + trimmed + "}" : trimmed;
        }
    }
}
