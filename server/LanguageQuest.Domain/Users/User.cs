namespace LanguageQuest.Domain.Users;

/// <summary>An account that can sign in. Game data lives on <see cref="Players.Player"/>.</summary>
public sealed class User
{
    public const int EmailMaxLength = 256;
    public const int DisplayNameMaxLength = 50;
    public const int PasswordHashMaxLength = 512;

    private User()
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>Normalized e-mail (trimmed, lower-case invariant). Unique.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Password hash produced by ASP.NET Core Identity's PasswordHasher. Never the plain password.</summary>
    public string PasswordHash { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public bool IsActive { get; private set; }

    public static User Create(Guid userId, string normalizedEmail, string displayName, DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        if (createdAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Timestamps must be UTC.", nameof(createdAtUtc));
        }

        return new User
        {
            UserId = userId,
            Email = normalizedEmail,
            DisplayName = displayName,
            CreatedAt = createdAtUtc,
            IsActive = true,
        };
    }

    public void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    /// <summary>Single place that defines how e-mails are compared and stored.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
