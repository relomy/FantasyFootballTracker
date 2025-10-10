namespace FantasyFootball.Application.Players;

public sealed class PlayersSnapshot
{
    private readonly IReadOnlyDictionary<string, PlayerLite> _map;

    public PlayersSnapshot(IReadOnlyDictionary<string, PlayerLite> map) => _map = map;

    public bool TryGet(string playerId, out PlayerLite player) =>
        _map.TryGetValue(playerId, out player!);

    public int Count => _map.Count;

    public IEnumerable<PlayerLite> All => _map.Values;
}
