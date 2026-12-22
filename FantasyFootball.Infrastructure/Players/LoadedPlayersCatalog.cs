using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// One catalog load: the players and the ESPN and Sportradar id lookups built from the same
/// payload. Immutable, so a reader holding one never sees players from one load and ids from another.
/// </summary>
public sealed class LoadedPlayersCatalog
{
    public static LoadedPlayersCatalog Empty { get; } =
        new(
            new PlayersSnapshot(new Dictionary<string, PlayerDetail>()),
            new SleeperPlayersIndex([], NullLogger.Instance),
            new Dictionary<string, string>(),
            new Dictionary<string, string>()
        );

    private readonly IReadOnlyDictionary<string, string> _espnToInternal;
    private readonly IReadOnlyDictionary<string, string> _sportradarToInternal;

    internal LoadedPlayersCatalog(
        PlayersSnapshot players,
        SleeperPlayersIndex index,
        IReadOnlyDictionary<string, string> espnToInternal,
        IReadOnlyDictionary<string, string> sportradarToInternal
    )
    {
        Players = players;
        Index = index;
        _espnToInternal = espnToInternal;
        _sportradarToInternal = sportradarToInternal;
    }

    public PlayersSnapshot Players { get; }

    internal SleeperPlayersIndex Index { get; }

    /// <summary>Try to map an ESPN numeric player id to our canonical internal id.</summary>
    public bool TryMapEspnToInternal(string espnId, out string internalId) =>
        TryMap(_espnToInternal, espnId, out internalId);

    /// <summary>Try to map a Sportradar player id to our canonical internal id.</summary>
    public bool TryMapSportradarToInternal(string sportradarId, out string internalId) =>
        TryMap(_sportradarToInternal, sportradarId, out internalId);

    private static bool TryMap(
        IReadOnlyDictionary<string, string> map,
        string key,
        out string internalId
    )
    {
        if (map.TryGetValue(key, out var id))
        {
            internalId = id;
            return true;
        }
        internalId = string.Empty;
        return false;
    }
}
