using LanguageQuest.Application.Common;

namespace LanguageQuest.Api.Endpoints;

/// <summary>Maps application <see cref="Error"/>s to RFC 7807 ProblemDetails responses.</summary>
internal static class ApiResults
{
    public static IResult Problem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (error.Type == ErrorType.Validation)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>(error.ValidationErrors ?? new Dictionary<string, string[]>()),
                title: error.Message,
                extensions: new Dictionary<string, object?> { ["code"] = error.Code });
        }

        var status = error.Type switch
        {
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status400BadRequest,
        };

        return TypedResults.Problem(
            statusCode: status,
            title: error.Message,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }

    public static IResult PlayerNotFound() =>
        Problem(new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account."));
}
