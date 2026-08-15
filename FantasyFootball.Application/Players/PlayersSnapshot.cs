namespace FantasyFootball.Application.Players;

public sealed class PlayersSnapshot
{
    private readonly IReadOnlyDictionary<string, PlayerDetail> _map;

    public PlayersSnapshot(IReadOnlyDictionary<string, PlayerDetail> map) => _map = map;

    /// <summary>Lightweight search-hit projection for a single player.</summary>
    public bool TryGet(string playerId, out PlayerLite player)
    {
        if (_map.TryGetValue(playerId, out var detail))
        {
            player = detail.ToLite();
            return true;
        }

        player = default!;
        return false;
    }

    /// <summary>Full detail projection for a single player.</summary>
    public bool TryGetDetail(string playerId, out PlayerDetail player) =>
        _map.TryGetValue(playerId, out player!);

    public int Count => _map.Count;

    public IEnumerable<PlayerLite> All => _map.Values.Select(d => d.ToLite());
}
