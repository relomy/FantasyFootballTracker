namespace FantasyFootball.Application.Configuration;

/// <summary>
/// Options binding for "Leagues" section in configuration.
/// Supports the legacy shape:
/// {
///   "Leagues": {
///     "sleeper": [ "1182720917335293952", "123..." ],
///     "espn":    [ "espn-league-1" ]
///   }
/// }
/// </summary>
public sealed class LeaguesOptions : Dictionary<string, List<string>>
{
    /// <summary>
    /// Returns a flattened list of league definitions across all providers.
    /// </summary>
    public IReadOnlyList<LeagueConfig> GetAll() =>
        this.SelectMany(kvp =>
                kvp.Value.Select(id => new LeagueConfig
                {
                    Provider = kvp.Key,
                    LeagueId = id,
                    LeagueName = id, // default to ID (can be enriched later)
                })
            )
            .ToList();
}

/// <summary>Represents a single configured league.</summary>
public sealed class LeagueConfig
{
    public string Provider { get; init; } = string.Empty;
    public string LeagueId { get; init; } = string.Empty;
    public string LeagueName { get; init; } = string.Empty;
}
