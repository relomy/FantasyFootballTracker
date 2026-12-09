using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.WaiverRanks;

/// <summary>
/// The Waiver ranks answer. Built through one factory per <see cref="State"/>, so only valid
/// combinations exist.
/// </summary>
public sealed record WaiverRanksDto
{
    private WaiverRanksDto(
        WaiverRanksState state,
        int week,
        DateTimeOffset lastUpdatedUtc,
        IReadOnlyList<WaiverRankingDto> positions
    )
    {
        State = state;
        Week = week;
        LastUpdatedUtc = lastUpdatedUtc;
        Positions = positions;
    }

    /// <summary>This week's rankings, last fetched at <paramref name="lastUpdatedUtc"/>.</summary>
    public static WaiverRanksDto Ready(
        int week,
        DateTimeOffset lastUpdatedUtc,
        IReadOnlyList<WaiverRankingDto> positions
    ) => new(WaiverRanksState.Ready, week, lastUpdatedUtc, positions);

    public WaiverRanksState State { get; }
    public int Week { get; }
    public DateTimeOffset LastUpdatedUtc { get; }
    public IReadOnlyList<WaiverRankingDto> Positions { get; }
}

public enum WaiverRanksState
{
    Ready,
}

/// <summary>One position's Waiver ranking, in the publisher's order.</summary>
public sealed record WaiverRankingDto(string Position, IReadOnlyList<WaiverRankEntryDto> Entries);

/// <summary>
/// A ranked player: the publisher's <paramref name="WaiverRank"/> (e.g. "RB3") and Expert note,
/// and the player's League availability in each configured league.
/// </summary>
public sealed record WaiverRankEntryDto(
    PlayerDetail Player,
    string WaiverRank,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ExpertNote,
    string PlayerPageUrl,
    IReadOnlyList<WaiverRankLeagueDto> Leagues,
    OwnershipHeadline OwnershipHeadline
);

public sealed record WaiverRankLeagueDto(
    string Provider,
    string LeagueId,
    string LeagueName,
    LeagueAvailabilityDto LeagueAvailability
);
