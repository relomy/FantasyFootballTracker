using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// What one configured league's roster fetch settled for the captured players, before any waiver
/// status is known: who owns whom, whether the roster is complete, and which positions the lineup
/// starts. Immutable; the snapshot builds it, looks up waiver statuses for
/// <see cref="AbsentPlayers"/>, then builds the league with both.
/// </summary>
internal sealed class LeagueRoster
{
    private readonly Dictionary<string, TeamWithPlayersDto> _owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _positions = new(StringComparer.Ordinal);
    private readonly bool _dataComplete;
    private readonly bool _dataAvailable;
    private readonly IReadOnlySet<string>? _lineup;

    private LeagueRoster(
        IReadOnlyList<TeamWithPlayersDto> teams,
        bool dataComplete,
        bool dataAvailable,
        IReadOnlySet<string>? lineup,
        IEnumerable<PlayerPosition> players
    )
    {
        Teams = teams;
        _dataComplete = dataComplete;
        _dataAvailable = dataAvailable;
        _lineup = lineup;
        foreach (var team in teams)
        {
            foreach (var player in team.Players)
                _owners.TryAdd(player.PlayerId, team);
        }
        foreach (var player in players)
            _positions.TryAdd(player.PlayerId, player.Position);
    }

    public IReadOnlyList<TeamWithPlayersDto> Teams { get; }

    /// <summary>A roster that loaded; a non-zero unmapped remainder leaves it incomplete.</summary>
    public static LeagueRoster Loaded(
        RosterDto roster,
        IReadOnlySet<string>? lineup,
        IReadOnlyCollection<PlayerPosition> players
    ) => new(roster.Teams, roster.UnmappedRemainder == 0, dataAvailable: true, lineup, players);

    /// <summary>A roster whose fetch failed (docs/adr/0004).</summary>
    public static LeagueRoster Unavailable { get; } =
        new([], dataComplete: false, dataAvailable: false, lineup: null, []);

    /// <summary>
    /// The verdict the roster alone settles, or null when it turns on the waiver status: a failed
    /// fetch is Unknown (Unavailable league); a player on a team is Owned, even on an Incomplete
    /// roster or without a slot; a position the lineup does not use is No roster slot; an
    /// incomplete roster is Unknown (Incomplete roster).
    /// </summary>
    public LeagueAvailability? VerdictOf(string playerId)
    {
        if (!_dataAvailable)
            return new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.UnavailableLeague
            );
        if (_owners.TryGetValue(playerId, out var team))
            return new LeagueAvailability.Owned(team);
        var position = _positions.GetValueOrDefault(playerId, PlayerPosition.Unknown);
        if (LineupPositions.HasNoSlotFor(_lineup, position))
            return new LeagueAvailability.NoRosterSlot();
        if (!_dataComplete)
            return new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.IncompleteRoster
            );
        return null;
    }

    /// <summary>The captured players the roster leaves to the waiver status lookup.</summary>
    public IReadOnlyList<string> AbsentPlayers() =>
        _positions.Keys.Where(id => VerdictOf(id) is null).ToList();
}
