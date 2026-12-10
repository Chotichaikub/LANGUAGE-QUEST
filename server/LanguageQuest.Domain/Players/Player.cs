using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Domain.Users;

namespace LanguageQuest.Domain.Players;

/// <summary>The in-game character of a <see cref="User"/>. MVP: exactly one player per user.</summary>
public sealed class Player
{
    public const int CharacterNameMaxLength = 30;

    private readonly List<PlayerLanguage> _languages = [];

    private Player()
    {
    }

    public Guid PlayerId { get; private set; }

    public Guid UserId { get; private set; }

    public User? User { get; private set; }

    public string CharacterName { get; private set; } = string.Empty;

    /// <summary>Avatar customization as JSON (shape defined by the Unity client in Phase 3). Nullable.</summary>
    public string? AvatarConfig { get; private set; }

    public int PlayerLevel { get; private set; }

    /// <summary>EXP and Coins are only ever changed by the backend (handoff §4 Reward Rules).</summary>
    public long TotalExp { get; private set; }

    public long Coins { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public IReadOnlyCollection<PlayerLanguage> Languages => _languages;

    public static Player Create(Guid playerId, Guid userId, string characterName, DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(characterName);
        if (createdAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Timestamps must be UTC.", nameof(createdAtUtc));
        }

        return new Player
        {
            PlayerId = playerId,
            UserId = userId,
            CharacterName = characterName,
            PlayerLevel = 1,
            TotalExp = 0,
            Coins = 0,
            CreatedAt = createdAtUtc,
        };
    }

    /// <summary>
    /// Adds a backend-decided reward and recomputes the level. Only called inside the reward transaction
    /// (quest completion); returns true when the player levelled up.
    /// </summary>
    public bool GrantReward(int exp, int coins)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exp);
        ArgumentOutOfRangeException.ThrowIfNegative(coins);

        var before = PlayerLevel;
        TotalExp += exp;
        Coins += coins;
        PlayerLevel = Math.Max(PlayerLevel, PlayerLevels.LevelFor(TotalExp));
        return PlayerLevel > before;
    }

    public PlayerLanguage StartLearning(int languageId, CefrLevel startingLevel)
    {
        if (_languages.Any(l => l.LanguageId == languageId))
        {
            throw new InvalidOperationException($"Player already learns language {languageId}.");
        }

        var language = PlayerLanguage.Create(PlayerId, languageId, startingLevel);
        _languages.Add(language);
        return language;
    }
}

/// <summary>A language the player is learning, with their current (reference) level in it.</summary>
public sealed class PlayerLanguage
{
    private PlayerLanguage()
    {
    }

    public int PlayerLanguageId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int LanguageId { get; private set; }

    public Language? Language { get; private set; }

    public CefrLevel CurrentLevel { get; private set; }

    public long LearningXp { get; private set; }

    internal static PlayerLanguage Create(Guid playerId, int languageId, CefrLevel level) => new()
    {
        PlayerId = playerId,
        LanguageId = languageId,
        CurrentLevel = level,
        LearningXp = 0,
    };
}
