using System.Security.Claims;
using LanguageQuest.Api.Auth;
using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;

namespace LanguageQuest.Api.Endpoints;

/// <summary>
/// /api/v1 endpoints (Phase 2 catalog/auth, Phase 4 NPCs and dialogues, Phase 5 quest engine, Phase 6 learning, Phase 7 AI and voice, Phase 8 achievements and dashboard). Endpoints stay thin: bind → call one application service → map the result.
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
        // M2.7 privacy: delete the account and all of its data (password required). The access token stops working
        // for player endpoints at once (404 player_not_found) and expires on its own.
        v1.MapPost("/players/me/delete", async (DeleteAccountRequest request, ClaimsPrincipal user, IAuthService auth, CancellationToken ct) =>
            {
                if (user.GetUserId() is not { } userId) return Results.Unauthorized();
                var result = await auth.DeleteAccountAsync(userId, request, ct);
                return result.IsSuccess ? Results.NoContent() : ToResult(result);
            })
            .RequireAuthorization()
            .RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);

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

        // MVP2: learning path for the Quest Board (literal segment, so it wins over /{quest}).
        quests.MapGet("/path", async (ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetPathAsync(userId, ct))
                : Results.Unauthorized());

        quests.MapGet("/{quest}", async (string quest, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetAsync(userId, quest, ct))
                : Results.Unauthorized());

        // MVP2 M2.3: assessment history of one quest (every finished try).
        quests.MapGet("/{quest}/attempts", async (string quest, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetAttemptsAsync(userId, quest, ct))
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

        // MVP2: submit by the step's key (content "id") instead of its order.
        quests.MapPost("/{quest}/steps/{stepKey}/submit", async (
            string quest, string stepKey, SubmitStepRequest request, ClaimsPrincipal user, IQuestService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.SubmitStepByKeyAsync(userId, quest, stepKey, request, ct))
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

        // ---- achievements & dashboard (Phase 8) ----
        v1.MapGet("/achievements", async (ClaimsPrincipal user, IAchievementService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetAsync(userId, ct))
                : Results.Unauthorized()).RequireAuthorization();

        v1.MapGet("/players/me/dashboard", async (ClaimsPrincipal user, IAchievementService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.GetDashboardAsync(userId, ct))
                : Results.Unauthorized()).RequireAuthorization();

        // ---- AI & voice gateway (Phase 7): keys stay on the server; Offline by default ----
        v1.MapGet("/ai/status", (IAiStatusProvider status) => Results.Ok(status.GetStatus())).AllowAnonymous();

        v1.MapPost("/npcs/{npcCode}/chat", async (
            string npcCode, NpcChatRequest request, ClaimsPrincipal user, INpcChatService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.ChatAsync(userId, npcCode, request, ct))
                : Results.Unauthorized())
            .RequireAuthorization()
            .RequireRateLimiting(AuthSetup.AiRateLimitPolicy);

        // ---- MVP2 M2.5: role-play conversations on quest steps (structured, scored on the server) ----
        var conversations = v1.MapGroup("/ai/conversations").RequireAuthorization().RequireRateLimiting(AuthSetup.AiRateLimitPolicy);
        conversations.MapPost("", async (StartConversationRequest request, ClaimsPrincipal user, IRolePlayService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.StartAsync(userId, request, ct))
                : Results.Unauthorized());
        conversations.MapPost("/{conversationId}/messages", async (
            string conversationId, ConversationMessageRequest request, ClaimsPrincipal user, IRolePlayService service, CancellationToken ct) =>
            user.GetUserId() is { } userId
                ? ToResult(await service.SendAsync(userId, conversationId, request, ct))
                : Results.Unauthorized());

        var speech = v1.MapGroup("/speech").RequireAuthorization().RequireRateLimiting(AuthSetup.AiRateLimitPolicy);

        // Body = raw audio (Content-Type audio/wav, audio/ogg, audio/webm or audio/mpeg), ?languageCode=en.
        speech.MapPost("/transcribe", async (HttpRequest http, ClaimsPrincipal user, ISpeechService service, IAiStatusProvider status,
            Microsoft.Extensions.Options.IOptions<AiOptions> options, string? languageCode, CancellationToken ct) =>
        {
            if (user.GetUserId() is not { } userId) return Results.Unauthorized();
            if (!status.GetStatus().SpeechToTextAvailable)
            {
                // Do not read the upload when there is nobody to send it to.
                return ToResult(await service.TranscribeAsync(userId, [], http.ContentType, languageCode, ct));
            }

            var max = options.Value.MaxAudioBytes;
            if (http.ContentLength is { } length && length > max)
            {
                return ApiResults.Problem(LanguageQuest.Application.Common.Error.Validation("audio", $"Audio must be at most {max} bytes."));
            }

            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await http.Body.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > max)
                {
                    return ApiResults.Problem(LanguageQuest.Application.Common.Error.Validation("audio", $"Audio must be at most {max} bytes."));
                }

                buffer.Write(chunk, 0, read);
            }

            return ToResult(await service.TranscribeAsync(userId, buffer.ToArray(), http.ContentType, languageCode, ct));
        });

        // Returns the audio itself (e.g. audio/mpeg).
        speech.MapPost("/synthesize", async (SynthesizeRequest request, ClaimsPrincipal user, ISpeechService service, CancellationToken ct) =>
        {
            if (user.GetUserId() is not { } userId) return Results.Unauthorized();
            var result = await service.SynthesizeAsync(userId, request, ct);
            return result.IsSuccess ? Results.File(result.Value!.Content, result.Value.ContentType) : ApiResults.Problem(result.Error!);
        });

        return endpoints;
    }

    private static IResult ToResult<T>(LanguageQuest.Application.Common.Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : ApiResults.Problem(result.Error!);
}
