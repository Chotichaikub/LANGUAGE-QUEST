using System.Net.Mail;
using System.Text.RegularExpressions;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Users;

namespace LanguageQuest.Application.Auth;

/// <summary>Input rules for registration and login. Field names match the JSON property names.</summary>
public static partial class AuthValidator
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;

    public static Dictionary<string, string[]> ValidateRegister(RegisterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();

        ValidateEmail(request.Email, errors);

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["Password is required."];
        }
        else if (request.Password.Length is < PasswordMinLength or > PasswordMaxLength)
        {
            errors["password"] = [$"Password must be {PasswordMinLength}–{PasswordMaxLength} characters."];
        }
        else if (!request.Password.Any(char.IsLetter) || !request.Password.Any(char.IsDigit))
        {
            errors["password"] = ["Password must contain at least one letter and one digit."];
        }

        ValidateName("displayName", request.DisplayName, User.DisplayNameMaxLength, required: true, errors);
        ValidateName("characterName", request.CharacterName, Player.CharacterNameMaxLength, required: false, errors);

        return errors;
    }

    public static Dictionary<string, string[]> ValidateLogin(LoginRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors["email"] = ["Email is required."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["Password is required."];
        }

        return errors;
    }

    private static void ValidateEmail(string? email, Dictionary<string, string[]> errors)
    {
        var trimmed = email?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors["email"] = ["Email is required."];
        }
        else if (trimmed.Length > User.EmailMaxLength
                 || !MailAddress.TryCreate(trimmed, out var parsed)
                 || !string.Equals(parsed.Address, trimmed, StringComparison.Ordinal)
                 || !parsed.Host.Contains('.', StringComparison.Ordinal))
        {
            errors["email"] = ["Email is not a valid address."];
        }
    }

    private static void ValidateName(string field, string? value, int maxLength, bool required,
        Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            if (required || value is not null)
            {
                errors[field] = [$"{field} is required."];
            }

            return;
        }

        if (trimmed.Length > maxLength)
        {
            errors[field] = [$"{field} must be at most {maxLength} characters."];
        }
        else if (!NamePattern().IsMatch(trimmed))
        {
            errors[field] = [$"{field} may contain letters, digits, spaces, '_' and '-' only."];
        }
    }

    // Letters (any script, incl. Thai combining marks), digits, space, underscore, hyphen.
    [GeneratedRegex(@"^[\p{L}\p{M}\p{N} _\-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
