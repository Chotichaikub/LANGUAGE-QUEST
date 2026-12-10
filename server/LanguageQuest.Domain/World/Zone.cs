namespace LanguageQuest.Domain.World;

/// <summary>A themed area of the world (Home, School, City, Office, ...).</summary>
public sealed class Zone
{
    public const int CodeMaxLength = 30;
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    private readonly List<Location> _locations = [];

    private Zone()
    {
    }

    public int ZoneId { get; private set; }

    public string ZoneCode { get; private set; } = string.Empty;

    public string ZoneName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    /// <summary>Minimum <see cref="Players.Player.PlayerLevel"/> to enter the zone.</summary>
    public int RequiredLevel { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<Location> Locations => _locations;
}

/// <summary>A place inside a zone (e.g. the Coffee Shop in City). <see cref="AssetKey"/> links it to Unity content.</summary>
public sealed class Location
{
    public const int CodeMaxLength = 50;
    public const int NameMaxLength = 100;
    public const int AssetKeyMaxLength = 100;

    private Location()
    {
    }

    public int LocationId { get; private set; }

    public int ZoneId { get; private set; }

    public Zone? Zone { get; private set; }

    public string LocationCode { get; private set; } = string.Empty;

    public string LocationName { get; private set; } = string.Empty;

    /// <summary>Key the Unity client uses to find the scene/prefab (Addressables key later). Not a file path.</summary>
    public string AssetKey { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }
}
