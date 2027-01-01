using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Common;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Players;
using LanguageQuest.Domain.Users;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Auth;

internal sealed partial class AuthService(
    LanguageQuestDbContext db,
    IPasswordHasher<User> passwordHasher,
    JwtTokenIssuer tokenIssuer,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Invalid email or password.";

    // Verified against when the e-mail is unknown, so both failure paths cost one hash verification
    // (no user enumeration through response timing).
    private static readonly Lazy<(User User, string Hash)> Dummy = new(() =>
    {
        var user = User.Create(Guid.Empty, "dummy@invalid.local", "dummy", DateTime.UnixEpoch);
        return (user, new PasswordHasher<User>().HashPassword(user, Guid.NewGuid().ToString("N")));
    });

    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var errors = AuthValidator.ValidateRegister(request);
        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        var email = User.NormalizeEmail(request.Email!);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false))
        {
            return EmailTaken();
        }

        var englishId = await db.Languages
            .Where(l => l.LanguageCode == Language.English && l.IsActive)
            .Select(l => (int?)l.LanguageId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Seed data missing: active language 'en' not found. Run the migrations.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var displayName = request.DisplayName!.Trim();
        var characterName = string.IsNullOrWhiteSpace(request.CharacterName) ? displayName : request.CharacterName.Trim();
        if (characterName.Length > Player.CharacterNameMaxLength)
        {
            characterName = characterName[..Player.CharacterNameMaxLength].TrimEnd();
        }

        var user = User.Create(Guid.CreateVersion7(), email, displayName, now);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password!));

        var player = Player.Create(Guid.CreateVersion7(), user.UserId, characterName, now);
        player.StartLearning(englishId, CefrLevel.A1);

        db.Users.Add(user);
        db.Players.Add(player);
        try
        {
            // One SaveChanges = one transaction: user, player and language are created together or not at all.
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Two concurrent registrations with the same e-mail: the unique index decides.
            return EmailTaken();
        }

        LogRegistered(logger, user.UserId, player.PlayerId);
        return CreateResponse(user, player.PlayerId);
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var errors = AuthValidator.ValidateLogin(request);
        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        var email = User.NormalizeEmail(request.Email!);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            var (dummyUser, dummyHash) = Dummy.Value;
            _ = passwordHasher.VerifyHashedPassword(dummyUser, dummyHash, request.Password!);
            return InvalidLogin();
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password!);
        if (verification == PasswordVerificationResult.Failed || !user.IsActive)
        {
            LogLoginFailed(logger, user.UserId);
            return InvalidLogin();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password!));
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var playerId = await db.Players
            .Where(p => p.UserId == user.UserId)
            .Select(p => (Guid?)p.PlayerId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (playerId is null)
        {
            return InvalidLogin();
        }

        return CreateResponse(user, playerId.Value);
    }

    public async Task<Result<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(request.Password)) return Error.Validation("password", "Type your password to confirm.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken).ConfigureAwait(false);
        if (user is null) return new Error(ErrorType.NotFound, "player_not_found", "No player exists for this account.");
        if (passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            LogDeleteRefused(logger, userId);
            return new Error(ErrorType.Unauthorized, "password_incorrect", "The password is not correct.");
        }

        var playerIds = await db.Players.Where(p => p.UserId == userId).Select(p => p.PlayerId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var playerQuestIds = await db.PlayerQuests.Where(pq => playerIds.Contains(pq.PlayerId)).Select(pq => pq.PlayerQuestId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // Explicit, child-first deletes (the same result on SQL Server and on providers without cascades),
        // saved by one SaveChanges, which is one transaction.
        db.AiConversations.RemoveRange(await db.AiConversations.Where(c => playerIds.Contains(c.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerQuestSteps.RemoveRange(await db.PlayerQuestSteps.Where(s => playerQuestIds.Contains(s.PlayerQuestId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.QuestAttempts.RemoveRange(await db.QuestAttempts.Where(a => playerQuestIds.Contains(a.PlayerQuestId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerQuests.RemoveRange(await db.PlayerQuests.Where(pq => playerIds.Contains(pq.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.RewardTransactions.RemoveRange(await db.RewardTransactions.Where(r => playerIds.Contains(r.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerVocabularies.RemoveRange(await db.PlayerVocabularies.Where(v => playerIds.Contains(v.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerMistakes.RemoveRange(await db.PlayerMistakes.Where(m => playerIds.Contains(m.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerProgressRecords.RemoveRange(await db.PlayerProgressRecords.Where(p => playerIds.Contains(p.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.AiUsages.RemoveRange(await db.AiUsages.Where(u => playerIds.Contains(u.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PlayerAchievements.RemoveRange(await db.PlayerAchievements.Where(a => playerIds.Contains(a.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.Players.RemoveRange(await db.Players.Include(p => p.Languages).Where(p => playerIds.Contains(p.PlayerId)).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogAccountDeleted(logger, userId);
        return true;
    }

    private AuthResponse CreateResponse(User user, Guid playerId)
    {
        var (token, expires) = tokenIssuer.Issue(user.UserId);
        return new AuthResponse(token, "Bearer", expires, user.UserId, playerId, user.DisplayName);
    }

    private static Error EmailTaken() =>
        new(ErrorType.Conflict, "email_taken", "An account with this email already exists.");

    private static Error InvalidLogin() =>
        new(ErrorType.Unauthorized, "invalid_credentials", InvalidCredentials);

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "User {UserId} registered with player {PlayerId}.")]
    private static partial void LogRegistered(ILogger logger, Guid userId, Guid playerId);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Failed login for user {UserId}.")]
    private static partial void LogLoginFailed(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "User {UserId} deleted their account and all player data.")]
    private static partial void LogAccountDeleted(ILogger logger, Guid userId);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Warning, Message = "Account deletion for user {UserId} refused: wrong password.")]
    private static partial void LogDeleteRefused(ILogger logger, Guid userId);
}
