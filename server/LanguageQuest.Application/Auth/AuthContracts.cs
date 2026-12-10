using LanguageQuest.Application.Common;

namespace LanguageQuest.Application.Auth;

/// <param name="CharacterName">Optional; defaults to <paramref name="DisplayName"/>.</param>
public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName, string? CharacterName = null);

public sealed record LoginRequest(string? Email, string? Password);

public sealed record AuthResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAtUtc,
    Guid UserId,
    Guid PlayerId,
    string DisplayName);

public interface IAuthService
{
    /// <summary>Creates user + player (+ English at A1) and returns an access token.</summary>
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    /// <summary>Returns an access token, or <see cref="ErrorType.Unauthorized"/> with one generic message for any failure.</summary>
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}
