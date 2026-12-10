using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using LanguageQuest.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LanguageQuest.Api.Auth;

public static class AuthSetup
{
    /// <summary>Rate-limit policy for /auth endpoints (per client IP).</summary>
    public const string AuthRateLimitPolicy = "auth";

    /// <summary>Rate-limit policy for the AI / speech endpoints (per signed-in user, Ai:PermitPerMinute).</summary>
    public const string AiRateLimitPolicy = "ai";

    public static IServiceCollection AddApiAuth(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            // Zero-config local development: when no Jwt:SigningKey is set, use a random key for this
            // process. Tokens then stop working after an API restart (log in again). Never in other environments.
            services.PostConfigure<JwtOptions>(o =>
            {
                if (string.IsNullOrWhiteSpace(o.SigningKey))
                {
                    o.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                }
            });
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false; // keep "sub" as "sub"
                bearer.TokenValidationParameters = jwt.Value.CreateValidationParameters();
            });
        services.AddAuthorization();

        var permitPerMinute = configuration.GetValue("RateLimiting:AuthPermitPerMinute", 10);
        var aiPermitPerMinute = configuration.GetValue("Ai:PermitPerMinute", 20);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
            options.AddPolicy(AiRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.User.GetUserId()?.ToString() ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = aiPermitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }

    /// <summary>UserId from the access token's "sub" claim, or null when absent/malformed.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;
    }
}
