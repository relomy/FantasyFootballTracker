using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>
/// Who an NFL team plays next and how that defense does against a position (GLOSSARY.md
/// "Next matchup").
/// </summary>
public interface INextMatchupSource
{
    /// <summary>
    /// Null when not offered; a known null when there is no matchup to show. Never throws for a
    /// failed read, only for the caller's own cancellation (docs/adr/0004).
    /// </summary>
    Task<Checked<NextMatchup?, DefenseRankReason>?> GetAsync(
        string? nflTeam,
        string? position,
        CancellationToken ct
    );
}

/// <summary>
/// The team's first game that hasn't kicked off, and how its opponent does against the position.
/// <paramref name="WeeksAway"/> counts from the current NFL week. <paramref name="AfterBye"/> says the
/// team's bye comes first: it is then the week before <paramref name="Week"/>.
/// </summary>
public sealed record NextMatchup(int Week, int WeeksAway, bool AfterBye, OpponentDefense Defense);

/// <summary>The source when no provider supplies defense ranks: never offered.</summary>
public sealed class NoNextMatchups : INextMatchupSource
{
    public Task<Checked<NextMatchup?, DefenseRankReason>?> GetAsync(
        string? nflTeam,
        string? position,
        CancellationToken ct
    ) => Task.FromResult<Checked<NextMatchup?, DefenseRankReason>?>(null);
}

/// <summary>The next-matchup answer on the wire: a null <paramref name="NextMatchup"/> is not offered.</summary>
public sealed record NextMatchupDto(Checked<NextMatchup?, DefenseRankReason>? NextMatchup);
