using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LanguageQuest.Infrastructure.Auth;

/// <summary>
/// Access-token settings (section <c>Jwt</c>). <see cref="SigningKey"/> is a secret: set it with
/// <c>dotnet user-secrets set "Jwt:SigningKey" "&lt;random 32+ chars&gt;"</c> or the environment variable
/// <c>Jwt__SigningKey</c>. In Development the API generates a temporary key when none is set.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinSigningKeyBytes = 32; // HMAC-SHA256 needs >= 256 bits

    public string Issuer { get; set; } = "LanguageQuest.Api";

    public string Audience { get; set; } = "LanguageQuest.Client";

    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 60;

    /// <summary>Validation parameters matching <see cref="JwtTokenIssuer.Issue"/>; used by the API's JwtBearer setup.</summary>
    public TokenValidationParameters CreateValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(SigningKeyBytes()),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.Sub,
    };

    internal byte[] SigningKeyBytes() => Encoding.UTF8.GetBytes(SigningKey);

    internal static bool HasValidKey(JwtOptions o) =>
        !string.IsNullOrWhiteSpace(o.SigningKey) && Encoding.UTF8.GetByteCount(o.SigningKey) >= MinSigningKeyBytes;
}
