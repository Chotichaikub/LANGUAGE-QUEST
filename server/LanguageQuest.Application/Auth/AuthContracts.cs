using LanguageQuest.Application.Common;

namespace LanguageQuest.Application.Auth;

/// <param name="CharacterName">Optional; defaults to <paramref name="DisplayName"/>.</param>
public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName, string? CharacterName = null);

public sealed record LoginRequest(string? Email, string? Password);

/// <summary>M2.7 privacy: the account password again, to confirm deleting the account and all its data.</summary>
public sealed record DeleteAccountRequest(string? Password);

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

    /// <summary>
    /// M2.7 privacy: deletes the user, the player and every row that belongs to them (progress, attempts, words,
    /// mistakes, rewards, achievements, AI usage and conversations). Needs the password. Not reversible.
    /// </summary>
    Task<Result<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken cancellationToken);
}
