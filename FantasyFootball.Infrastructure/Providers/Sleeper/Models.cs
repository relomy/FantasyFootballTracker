using System.Text.Json;
using System.Text.Json.Serialization;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

internal sealed record SleeperLeague(
    string league_id,
    string name,
    int season,
    string sport,
    string? previous_league_id = null,
    List<string>? roster_positions = null,
    SleeperLeagueSettings? settings = null
);

/// <summary>
/// The league settings the waiver status lookup reads, decoded by <see cref="SleeperWaiverRuns"/>,
/// and the playoff ones, decoded by <see cref="SleeperPlayoffSeason"/>.
/// The meanings were recorded live (wiki 2026-12-05-waiver-status-research and
/// issue172-pr3-sleeper-evidence); a waiver type of 2 is FAAB, and it only changes how claims
/// resolve, never whether a player is on waivers.
/// </summary>
internal sealed record SleeperLeagueSettings(
    int? waiver_type = null,
    int? waiver_clear_days = null,
    int? waiver_day_of_week = null,
    int? daily_waivers = null,
    int? daily_waivers_hour = null,
    int? daily_waivers_days = null,
    int? playoff_week_start = null,
    int? playoff_teams = null,
    int? playoff_round_type = null
);

// Shape of GET /v1/league/{id}/users: carries user_id and display_name but no username.
internal sealed record SleeperUser(
    string user_id,
    string? display_name,
    SleeperUserMetadata? metadata
);

// Shape of GET /v1/user/{handle}: only the durable user_id is needed.
internal sealed record SleeperUserLookup(string? user_id);

internal sealed record SleeperUserMetadata(string? team_name);

internal sealed record SleeperRoster(
    int roster_id,
    string? owner_id,
    List<string>? players,
    List<string>? co_owners = null,
    List<string>? starters = null,
    List<string>? reserve = null,
    SleeperRosterSettings? settings = null
);

// Standings inside a roster: fpts is whole points, fpts_decimal the hundredths.
internal sealed record SleeperRosterSettings(
    [property: JsonConverter(typeof(LenientIntConverter))] int? wins = null,
    [property: JsonConverter(typeof(LenientIntConverter))] int? losses = null,
    [property: JsonConverter(typeof(LenientIntConverter))] int? ties = null,
    [property: JsonConverter(typeof(LenientIntConverter))] int? fpts = null,
    [property: JsonConverter(typeof(LenientIntConverter))] int? fpts_decimal = null
);

// One side of GET /v1/league/{id}/matchups/{week}: the two entries of a pairing share a matchup_id,
// which is null while the week has no pairing. starters hold player ids, "0" for an empty slot.
internal sealed record SleeperMatchupEntry(
    int roster_id,
    int? matchup_id = null,
    List<string>? starters = null,
    decimal? points = null,
    decimal? custom_points = null
);

// One game of GET /v1/league/{id}/winners_bracket: match m of round r, p the place it decides.
internal sealed record SleeperBracketGame(
    int m,
    int r,
    JsonElement? t1 = null,
    JsonElement? t2 = null,
    int? w = null,
    SleeperBracketFrom? t1_from = null,
    SleeperBracketFrom? t2_from = null,
    int? p = null
);

// Where a side comes from: the winner (w) or loser (l) of match m.
internal sealed record SleeperBracketFrom(int? w = null, int? l = null);

/// <summary>The NFL state. Its leg is the transactions round, the NFL week, which turns over on Wednesday at midnight Pacific.</summary>
internal sealed record SleeperState(
    string season_type,
    int? week,
    string? league_season = null,
    int? leg = null,
    string? season = null
);

/// <summary>
/// One game of Sleeper's undocumented regular-season schedule. Its date is the US Eastern game
/// day; its status was seen as pre_game, complete and canceled (wiki issue172-pr3-sleeper-evidence).
/// </summary>
internal sealed record SleeperScheduleGame(
    int week,
    string? date,
    string? status,
    string? home,
    string? away
)
{
    /// <summary>The Eastern game day; null when <c>date</c> is missing or not yyyy-MM-dd.</summary>
    public DateOnly? Day =>
        DateOnly.TryParseExact(
            date,
            "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,
            out var day
        )
            ? day
            : null;
}

public sealed record SleeperTransaction(
    string status,
    string type,
    SleeperTransactionSettings? settings,
    int leg,
    Dictionary<string, int>? adds,
    Dictionary<string, int>? drops,
    List<int>? roster_ids,
    string? transaction_id = null,
    long? created = null,
    long? status_updated = null,
    List<SleeperDraftPick>? draft_picks = null
);

/// <summary>
/// A draft pick a trade moved: <c>previous_owner_id</c> gave it to <c>owner_id</c> (roster ids).
/// </summary>
public sealed record SleeperDraftPick(
    [property: JsonConverter(typeof(FlexibleStringConverter))] string? season,
    int round,
    int? previous_owner_id,
    int? owner_id
);

public sealed record SleeperTransactionSettings(
    [property: JsonPropertyName("waiver_bid")] int? WaiverBid,
    int? seq = null
);

public sealed record SleeperTrendingEntry(
    [property: JsonPropertyName("player_id")] string PlayerId,
    int Count
);

internal sealed record SleeperPlayer(
    string? first_name,
    string? last_name,
    string? full_name,
    string? position,
    string? team, // NFL team code like "SF"
    [property: JsonConverter(typeof(FlexibleStringConverter))] string? espn_id,
    int? search_rank,
    // Tier-1 enrichment (all optional in the bulk payload)
    string? injury_status = null,
    int? age = null,
    int? years_exp = null,
    string? sportradar_id = null
);
