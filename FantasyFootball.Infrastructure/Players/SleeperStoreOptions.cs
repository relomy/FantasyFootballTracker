namespace FantasyFootball.Infrastructure.Players;

public sealed class SleeperStoreOptions
{
    /// <summary>Directory for player files, e.g., "./data".</summary>
    public string Directory { get; set; } = "./data";

    /// <summary>Payload file name (supports .gz).</summary>
    public string FileName { get; set; } = "players-nfl.json.gz";

    /// <summary>Metadata file name.</summary>
    public string MetaFileName { get; set; } = "players-nfl.meta.json";

    /// <summary>Max age before we attempt a conditional refresh.</summary>
    public int MaxAgeHours { get; set; } = 24;

    /// <summary>If true, payload is stored gzipped.</summary>
    public bool Compressed { get; set; } = true;
}
