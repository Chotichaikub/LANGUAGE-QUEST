using System.Security.Claims;
using LanguageQuest.Api.Auth;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Endpoints;

/// <summary>
/// /api/v1 endpoints (Phase 2 catalog/auth, Phase 4 NPCs and dialogues, Phase 5 quest engine, Phase 6 learning). Endpoints stay thin: bind → call one application service → map the result.
/// </summary>
public static class V1Endpoints
{
    public const string Prefix = "/api/v1";

    public static IEndpointRouteBuilder MapV1Endpoints(this IEndpointRouteBuilder endpoints)
    {
        var v1 = endpoints.MapGroup(Prefix);

        // ---- auth (anonymous, rate limited) ----
        var auth = v1.MapGroup("/auth").AllowAnonymous().RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);

        auth.MapPost("/register", async (RegisterRequest request, IAuthService service, CancellationToken ct) =>
        {
            var result = await service.RegisterAsync(request, ct);
            return result.IsSuccess
                ? Results.Created($"{Prefix}/players/me", result.Value)
                : ApiResults.Problem(result.Error!);
        });

        auth.MapPost("/login", async (LoginRequest request, IAuthService service, CancellationToken ct) =>
        {
            var result = await service.LoginAsync(request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
        });

        // ---- player (authenticated) ----
        v1.MapGet("/players/me", async (ClaimsPrincipal user, IPlayerQueries queries, CancellationToken ct) =>
        {
            if (user.GetUserId() is not { } userId)
            {
                return Results.Unauthorized();
            }

            var player = await queries.GetByUserIdAsync(userId, ct);
            return player is null ? ApiResults.PlayerNotFound() : Results.Ok(player);
        }).RequireAuthorization();

        // ---- world catalog (public master data) ----
        v1.MapGet("/languages", async (ICatalogQueries queries, CancellationToken ct) =>
            Results.Ok(await queries.GetLanguagesAsync(ct))).AllowAnonymous();

        v1.MapGet("/world/zones", async (ICatalogQueries queries, CancellationToken ct) =>
            Results.Ok(await queries.GetZonesAsync(ct))).AllowAnonymous();

        // ---- quests (authenticated: status is per player) ----
        v1.MapGet("/quests", async (
            ClaimsPrincipal user,
            ICatalogQueries queries,
            string? languageCode,
            string? zoneCode,
            string? levelCode,
            CancellationToken ct) =>
        {
            if (user.GetUserId() is not { } userId)
            {
                return Results.Unauthorized();
            }

            var result = await queries.GetQuestsForUserAsync(userId, new QuestFilter(languageCode, zoneCode, levelCode), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
        }).RequireAuthorization();

        // ---- quest engine (authenticated; {quest} = quest id or code, e.g. 5 or CITY-001) ----
        var quests = v1.MapGroup("/quests").RequireAuthorization();

        quests.MapGet("/{quest}", async (string quest, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetAsync(userId, quest, ct))
                : Results.Unauthorized());

        quests.MapPost("/{quest}/start", async (string quest, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.StartAsync(userId, quest, ct))
                : Results.Unauthorized());

        quests.MapPost("/{quest}/steps/{stepOrder:int}/submit", async (
            string quest, int stepOrder, SubmitStepRequest request, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.SubmitStepAsync(userId, quest, stepOrder, request, ct))
                : Results.Unauthorized());

        quests.MapPost("/{quest}/complete", async (string quest, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.CompleteAsync(userId, quest, ct))
                : Results.Unauthorized());

        // ---- learning engine (Phase 6) ----
        v1.MapGet("/vocabulary", async (ILearningService service, string? languageCode, string? levelCode, string? category, CancellationToken ct) =>
            ToResult(await service.GetVocabularyAsync(new VocabularyFilter(languageCode, levelCode, category), ct))).AllowAnonymous();

        var learning = v1.MapGroup("/learning").RequireAuthorization();

        learning.MapGet("/review", async (ClaimsPrincipal user, ILearningService service, int? limit, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetReviewQueueAsync(userId, LearningRules.ClampLimit(limit), ct))
                : Results.Unauthorized());

        learning.MapPost("/review", async (ReviewAnswerRequest request, ClaimsPrincipal user, ILearningService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.SubmitReviewAsync(userId, request, ct))
                : Results.Unauthorized());

        learning.MapGet("/progress", async (ClaimsPrincipal user, ILearningService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetProgressAsync(userId, ct))
                : Results.Unauthorized());

        learning.MapGet("/recommendations", async (ClaimsPrincipal user, ILearningService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetRecommendationsAsync(userId, ct))
                : Results.Unauthorized());

        // ---- NPCs and guided dialogues (public content; practice only, rewards are server-side in Phase 5) ----
        v1.MapGet("/npcs", async (IDialogueQueries queries, string? locationCode, string? languageCode, CancellationToken ct) =>
        {
            var result = await queries.GetNpcsAsync(new NpcFilter(locationCode, languageCode), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
        }).AllowAnonymous();

        v1.MapGet("/dialogues/{dialogueCode}", async (string dialogueCode, IDialogueQueries queries, CancellationToken ct) =>
        {
            var result = await queries.GetDialogueAsync(dialogueCode, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
        }).AllowAnonymous();

        return endpoints;
    }

    private static IResult ToResult<T>(LanguageQuest.Application.Common.Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
}
