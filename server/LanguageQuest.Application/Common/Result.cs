namespace LanguageQuest.Application.Common;

public enum ErrorType
{
    Validation = 1,
    Unauthorized = 2,
    NotFound = 3,
    Conflict = 4,

    /// <summary>The resource exists but cannot be served right now (e.g. invalid content). HTTP 503.</summary>
    Unavailable = 5,

    /// <summary>A quota was used up (e.g. the daily AI limit). HTTP 429.</summary>
    TooManyRequests = 6,
}

/// <summary>An expected failure of a use case. The API maps it to ProblemDetails.</summary>
public sealed record Error(
    ErrorType Type,
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null)
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(ErrorType.Validation, "validation_failed", "One or more validation errors occurred.", errors);

    public static Error Validation(string field, string message) =>
        Validation(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>Success value or <see cref="Error"/>; use cases return this instead of throwing for expected failures.</summary>
public sealed class Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(Error error) => new(default, error ?? throw new ArgumentNullException(nameof(error)));

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure(error);
}
