// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;
using System.Globalization;
using Unity.Scripting.LifecycleManagement;

namespace LanguageQuest.Client.Api
{
    // Mirrors the API auth contracts (camelCase JSON, JsonUtility field names). Engine-independent.

    [Serializable]
    public sealed class LoginRequestData
    {
        public string email;
        public string password;
    }

    /// <summary>Body of POST /players/me/delete (M2.7 privacy): the password confirms deleting everything.</summary>
    [Serializable]
    public sealed class DeleteAccountRequestData
    {
        public string password;
    }

    [Serializable]
    public sealed class RegisterRequestData
    {
        public string email;
        public string password;
        public string displayName;
        public string characterName;
    }

    [Serializable]
    public sealed class AuthResponseData
    {
        public string accessToken;
        public string tokenType;
        public string expiresAtUtc;
        public string userId;
        public string playerId;
        public string displayName;
    }

    /// <summary>RFC 7807 problem body returned by the API on errors (the "errors" map is not read).</summary>
    [Serializable]
    public sealed class ProblemData
    {
        public string title;
        public string code;
        public int status;
    }

    /// <summary>
    /// The signed-in player for this run of the game. Kept in memory only (never written to disk):
    /// closing the game signs out. Access tokens expire after 60 minutes (server setting).
    /// </summary>
    public static class AuthSession
    {
        [NoAutoStaticsCleanup] public static string AccessToken { get; private set; }
        [NoAutoStaticsCleanup] public static DateTime ExpiresAtUtc { get; private set; }
        [NoAutoStaticsCleanup] public static string DisplayName { get; private set; }
        [NoAutoStaticsCleanup] public static string PlayerId { get; private set; }

        /// <summary>Clock used for expiry checks (replaceable in tests).</summary>
        [NoAutoStaticsCleanup] public static Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

        /// <summary>True while a token exists and has more than 30 seconds left.</summary>
        public static bool IsLoggedIn =>
            !string.IsNullOrEmpty(AccessToken) && UtcNow() < ExpiresAtUtc.AddSeconds(-30);

        public static bool SignIn(AuthResponseData response)
        {
            if (response == null || string.IsNullOrEmpty(response.accessToken)) return false;
            if (!DateTime.TryParse(response.expiresAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var expires))
            {
                return false;
            }

            AccessToken = response.accessToken;
            ExpiresAtUtc = DateTime.SpecifyKind(expires, DateTimeKind.Utc);
            DisplayName = response.displayName;
            PlayerId = response.playerId;
            return true;
        }

        public static void SignOut()
        {
            AccessToken = null;
            ExpiresAtUtc = default;
            DisplayName = null;
            PlayerId = null;
        }
    }

    /// <summary>Thai messages for API problems shown to players (no technical details).</summary>
    public static class AuthMessages
    {
        public static string ForProblem(long status, string code)
        {
            switch (code)
            {
                case "invalid_credentials": return "อีเมลหรือรหัสผ่านไม่ถูกต้อง";
                case "email_taken": return "อีเมลนี้มีบัญชีอยู่แล้ว ลองเข้าสู่ระบบแทน";
                case "validation_failed":
                    return "ข้อมูลไม่ถูกต้อง: อีเมลต้องถูกรูปแบบ, รหัสผ่าน 8–128 ตัวและมีทั้งตัวอักษรกับตัวเลข, ชื่อใช้ได้เฉพาะตัวอักษร/ตัวเลข/เว้นวรรค";
            }

            if (status == 429) return "ลองบ่อยเกินไป กรุณารอสักครู่แล้วลองใหม่";
            if (status == 401) return "เซสชันหมดอายุ กรุณาเข้าสู่ระบบใหม่";
            if (status == 0) return "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้ ตรวจสอบว่า API ทำงานอยู่";
            if (status == 503 || code == "service_unavailable") return "เซิร์ฟเวอร์ไม่พร้อมชั่วคราว ลองใหม่อีกครั้งในไม่กี่วินาที";
            if (status >= 500) return "เซิร์ฟเวอร์มีปัญหา กรุณาลองใหม่ภายหลัง";
            return "เกิดข้อผิดพลาด (" + status + ")";
        }
    }
}
