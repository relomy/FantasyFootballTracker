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

/// <summary>
/// One position's Waiver ranking, in the publisher's order. <paramref name="TotalRanked"/> is how
/// many players the publisher ranked, which can be more than the <paramref name="Entries"/> sent.
/// </summary>
public sealed record WaiverRankingDto(
    string Position,
    int TotalRanked,
    IReadOnlyList<WaiverRankEntryDto> Entries
);

/// <summary>
/// A ranked player: the publisher's <see cref="WaiverRank"/> (e.g. "RB3") and Expert note, and the
/// player's League availability in each configured league. It carries either the canonical
/// <see cref="Player"/> or, for an Unmatched player, what the publisher called them.
/// </summary>
public sealed record WaiverRankEntryDto
{
    private WaiverRankEntryDto(
        PlayerDetail? player,
        UnmatchedPlayerDto? unmatched,
        string waiverRank,
        string? expertNote,
        string playerPageUrl,
        IReadOnlyList<WaiverRankLeagueDto> leagues,
        OwnershipHeadline ownershipHeadline
    )
    {
        Player = player;
        Unmatched = unmatched;
        WaiverRank = waiverRank;
        ExpertNote = expertNote;
        PlayerPageUrl = playerPageUrl;
        Leagues = leagues;
        OwnershipHeadline = ownershipHeadline;
    }

    public static WaiverRankEntryDto Matched(
        PlayerDetail player,
        string waiverRank,
        string? expertNote,
        string playerPageUrl,
        IReadOnlyList<WaiverRankLeagueDto> leagues,
        OwnershipHeadline ownershipHeadline
    ) => new(player, null, waiverRank, expertNote, playerPageUrl, leagues, ownershipHeadline);

    /// <summary>No canonical player to look up, so every league in <paramref name="leagues"/> is Unknown.</summary>
    public static WaiverRankEntryDto UnmatchedPlayer(
        UnmatchedPlayerDto player,
        string waiverRank,
        string? expertNote,
        string playerPageUrl,
        IEnumerable<(string Provider, string LeagueId, string LeagueName)> leagues
    ) =>
        new(
            null,
            player,
            waiverRank,
            expertNote,
            playerPageUrl,
            [
                .. leagues.Select(l => new WaiverRankLeagueDto(
                    l.Provider,
                    l.LeagueId,
                    l.LeagueName,
                    LeagueAvailabilityDto.Unknown(LeagueAvailability.UnknownReason.UnmatchedPlayer)
                )),
            ],
            OwnershipHeadline.Unknown
        );

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PlayerDetail? Player { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UnmatchedPlayerDto? Unmatched { get; }

    public string WaiverRank { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpertNote { get; }

    public string PlayerPageUrl { get; }
    public IReadOnlyList<WaiverRankLeagueDto> Leagues { get; }
    public OwnershipHeadline OwnershipHeadline { get; }
}

/// <summary>The publisher's name, position and NFL team for an Unmatched player.</summary>
public sealed record UnmatchedPlayerDto(string FullName, string Position, string NflTeam);

public sealed record WaiverRankLeagueDto(
    string Provider,
    string LeagueId,
    string LeagueName,
    LeagueAvailabilityDto LeagueAvailability
);
