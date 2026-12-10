namespace LanguageQuest.Application.Players;

public sealed record PlayerLanguageDto(string LanguageCode, string LanguageName, string CurrentLevel, long LearningXp);

public sealed record PlayerProfileDto(
    Guid PlayerId,
    Guid UserId,
    string Email,
    string DisplayName,
    string CharacterName,
    string? AvatarConfig,
    int PlayerLevel,
    long TotalExp,
    long Coins,
    IReadOnlyList<PlayerLanguageDto> Languages,
    long ExpForNextLevel);

public interface IPlayerQueries
{
    /// <summary>The player of an active user, or null.</summary>
    Task<PlayerProfileDto?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);
}
