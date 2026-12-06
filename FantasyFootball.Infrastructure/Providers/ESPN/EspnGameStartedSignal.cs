using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Ownership;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// "Has this player's NFL game started" from the lock flags on ESPN's free agents and players on
/// waivers: the same read as the waiver status, so a player Sleeper gives no ESPN id still answers.
/// A player rostered in one ESPN league can be unrostered in another, so the configured leagues are
/// asked in order, each only for the players still undecided. Both lock flags true is Started, both
/// false Not started (recorded live before and after games; mid-game is inferred); a split, a failed
/// read or no entry is Unknown. A read is reused up to 5 minutes, so a kickoff can take that long
/// to show.
/// </summary>
public sealed class EspnGameStartedSignal(EspnPlayerPool pool, IOptions<LeaguesOptions> leagues)
    : IGameStartedSignal
{
    private readonly IReadOnlyList<string> _espnLeagues = leagues
        .Value.Where(kv => string.Equals(kv.Key.Trim(), "espn", StringComparison.OrdinalIgnoreCase))
        .SelectMany(kv => kv.Value)
        .Distinct(StringComparer.Ordinal)
        .ToList();

    public async Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var answers = playerIds
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(id => id, _ => GameStart.Unknown, StringComparer.Ordinal);
        foreach (var leagueId in _espnLeagues)
        {
            var undecided = answers.Where(a => a.Value == GameStart.Unknown).Select(a => a.Key);
            var ask = undecided.ToList();
            if (ask.Count == 0)
                break;
            foreach (var (playerId, entry) in await pool.GetAsync(leagueId, ask, ct))
                answers[playerId] = GameStartOf(entry);
        }
        return answers;
    }

    private static GameStart GameStartOf(EspnPoolPlayer entry) =>
        (entry.LineupLocked, entry.RosterLocked) switch
        {
            (true, true) => GameStart.Started,
            (false, false) => GameStart.NotStarted,
            _ => GameStart.Unknown,
        };
}
