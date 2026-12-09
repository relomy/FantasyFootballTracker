using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.WaiverRanks;

/// <summary>
/// The Waiver ranks answer of one <see cref="Panel"/>. Built through one factory per
/// <see cref="State"/>, so only valid combinations exist.
/// </summary>
public sealed record WaiverRanksDto
{
    private WaiverRanksDto(WaiverRanksState state, ExpertPanel panel)
    {
        State = state;
        Panel = panel;
    }

    /// <summary>
    /// This week's rankings, each position in its own <see cref="WaiverRankingState"/>.
    /// <paramref name="lastUpdatedUtc"/> is the oldest fetch of the positions that have ranks, null
    /// when none has. <paramref name="isStale"/> when a later refresh failed.
    /// </summary>
    public static WaiverRanksDto Ready(
        ExpertPanel panel,
        int week,
        DateTimeOffset? lastUpdatedUtc,
        bool isStale,
        IReadOnlyList<WaiverRankingDto> positions
    ) =>
        new(WaiverRanksState.Ready, panel)
        {
            Week = week,
            LastUpdatedUtc = lastUpdatedUtc,
            IsStale = isStale,
            Positions = positions,
        };

    /// <summary>The panel's feed is not set up (FantasyPros: no API key).</summary>
    public static WaiverRanksDto NotConfigured(ExpertPanel panel) =>
        new(WaiverRanksState.NotConfigured, panel);

    /// <summary>The panel has no ranking for <paramref name="week"/> yet, at any position.</summary>
    public static WaiverRanksDto NotPublished(ExpertPanel panel, int week) =>
        new(WaiverRanksState.NotPublished, panel) { Week = week };

    /// <summary>Sleeper has no current regular-season week.</summary>
    public static WaiverRanksDto Offseason(ExpertPanel panel) =>
        new(WaiverRanksState.Offseason, panel);

    /// <summary>A read failed and there is no earlier good copy to serve, at any position.</summary>
    public static WaiverRanksDto Unavailable(ExpertPanel panel) =>
        new(WaiverRanksState.Unavailable, panel);

    public WaiverRanksState State { get; }

    /// <summary>Whose ranking this is.</summary>
    public ExpertPanel Panel { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Week { get; private init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? LastUpdatedUtc { get; private init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsStale { get; private init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<WaiverRankingDto>? Positions { get; private init; }
}

public enum WaiverRanksState
{
    Ready,
    NotConfigured,
    NotPublished,
    Offseason,
    Unavailable,
}

/// <summary>
/// One position's Waiver ranking, in the panel's order. Built through one factory per
/// <see cref="State"/>, so only valid combinations exist.
/// </summary>
public sealed record WaiverRankingDto
{
    private WaiverRankingDto(string position, WaiverRankingState state)
    {
        Position = position;
        State = state;
    }

    /// <summary>
    /// <paramref name="totalRanked"/> is how many players the panel ranked, which can be more
    /// than the <paramref name="entries"/> sent. <paramref name="isStale"/> when a later refresh
    /// failed.
    /// </summary>
    public static WaiverRankingDto Ready(
        string position,
        bool isStale,
        int totalRanked,
        IReadOnlyList<WaiverRankEntryDto> entries
    ) =>
        new(position, WaiverRankingState.Ready)
        {
            IsStale = isStale,
            TotalRanked = totalRanked,
            Entries = entries,
        };

    /// <summary>The panel has no ranking for this week yet.</summary>
    public static WaiverRankingDto NotPublished(string position) =>
        new(position, WaiverRankingState.NotPublished);

    /// <summary>The read failed and there is no earlier good copy to serve.</summary>
    public static WaiverRankingDto Unavailable(string position) =>
        new(position, WaiverRankingState.Unavailable);

    public string Position { get; }
    public WaiverRankingState State { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsStale { get; private init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TotalRanked { get; private init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<WaiverRankEntryDto>? Entries { get; private init; }
}

public enum WaiverRankingState
{
    Ready,
    NotPublished,
    Unavailable,
}

/// <summary>
/// A ranked player: the panel's <see cref="WaiverRank"/> (e.g. "RB3"), Expert note, player page and
/// <see cref="FaabRange"/> (each only when the panel gives one), and the
/// player's League availability in each configured league. It carries either the canonical
/// <see cref="Player"/> or, for an Unmatched player, what the panel called them.
/// </summary>
public sealed record WaiverRankEntryDto
{
    private WaiverRankEntryDto(
        PlayerDetail? player,
        UnmatchedPlayerDto? unmatched,
        string waiverRank,
        string? expertNote,
        string? playerPageUrl,
        FaabRangeDto? faabRange,
        IReadOnlyList<WaiverRankLeagueDto> leagues,
        OwnershipHeadline ownershipHeadline
    )
    {
        Player = player;
        Unmatched = unmatched;
        WaiverRank = waiverRank;
        ExpertNote = expertNote;
        PlayerPageUrl = playerPageUrl;
        FaabRange = faabRange;
        Leagues = leagues;
        OwnershipHeadline = ownershipHeadline;
    }

    public static WaiverRankEntryDto Matched(
        PlayerDetail player,
        string waiverRank,
        string? expertNote,
        string? playerPageUrl,
        FaabRangeDto? faabRange,
        IReadOnlyList<WaiverRankLeagueDto> leagues,
        OwnershipHeadline ownershipHeadline
    ) =>
        new(
            player,
            null,
            waiverRank,
            expertNote,
            playerPageUrl,
            faabRange,
            leagues,
            ownershipHeadline
        );

    /// <summary>No canonical player to look up, so every league in <paramref name="leagues"/> is Unknown.</summary>
    public static WaiverRankEntryDto UnmatchedPlayer(
        UnmatchedPlayerDto player,
        string waiverRank,
        string? expertNote,
        string? playerPageUrl,
        FaabRangeDto? faabRange,
        IEnumerable<LeagueRef> leagues
    ) =>
        new(
            null,
            player,
            waiverRank,
            expertNote,
            playerPageUrl,
            faabRange,
            [
                .. leagues.Select(l =>
                    WaiverRankLeagueDto.For(
                        l,
                        LeagueAvailabilityDto.Unknown(
                            LeagueAvailability.UnknownReason.UnmatchedPlayer
                        )
                    )
                ),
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

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerPageUrl { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FaabRangeDto? FaabRange { get; }

    public IReadOnlyList<WaiverRankLeagueDto> Leagues { get; }
    public OwnershipHeadline OwnershipHeadline { get; }
}

/// <summary>
/// An Expert panel's suggested FAAB bid for a player, in the panel's own numbers (no unit is
/// stated). <c>Low</c> = <c>High</c> = 0 is a real range: bid nothing.
/// </summary>
public sealed record FaabRangeDto(decimal Low, decimal High);

/// <summary>The panel's name, position and NFL team for an Unmatched player.</summary>
public sealed record UnmatchedPlayerDto(string FullName, string Position, string NflTeam);

public sealed record WaiverRankLeagueDto(
    string Provider,
    string LeagueId,
    string LeagueName,
    LeagueAvailabilityDto LeagueAvailability
)
{
    public static WaiverRankLeagueDto For(LeagueRef league, LeagueAvailabilityDto availability) =>
        new(league.Provider, league.LeagueId, league.LeagueName, availability);
}

/// <summary>Which Configured league an answer is about.</summary>
public sealed record LeagueRef(string Provider, string LeagueId, string LeagueName);
