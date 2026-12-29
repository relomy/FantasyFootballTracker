using System.Text.Json.Serialization;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnLeague
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("seasonId")]
    public int SeasonId { get; set; }

    [JsonPropertyName("gameId")]
    public int GameId { get; set; }

    [JsonPropertyName("settings")]
    public EspnSettings? Settings { get; set; }

    [JsonPropertyName("status")]
    public EspnStatus? Status { get; set; }

    [JsonPropertyName("teams")]
    public List<EspnTeamSummary>? Teams { get; set; }

    [JsonPropertyName("members")]
    public List<EspnMember>? Members { get; set; }

    // derived convenience property
    [JsonIgnore]
    public string? Name => Settings?.Name;
}

public sealed class EspnSettings
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("rosterSettings")]
    public EspnRosterSettings? RosterSettings { get; set; }
}

public sealed class EspnRosterSettings
{
    /// <summary>
    /// Starting and bench slot counts keyed by ESPN lineup slot id (mSettings
    /// <c>settings.rosterSettings.lineupSlotCounts</c>); a zero count means the league does not use it.
    /// </summary>
    [JsonPropertyName("lineupSlotCounts")]
    public Dictionary<string, int>? LineupSlotCounts { get; set; }
}

public sealed class EspnStatus
{
    [JsonPropertyName("currentMatchupPeriod")]
    public int CurrentMatchupPeriod { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("latestScoringPeriod")]
    public int LatestScoringPeriod { get; set; }

    [JsonPropertyName("firstScoringPeriod")]
    public int FirstScoringPeriod { get; set; }

    [JsonPropertyName("finalScoringPeriod")]
    public int FinalScoringPeriod { get; set; }
}

/// <summary>
/// The league's schedule (mMatchup <c>schedule</c>) and the matchup period it is on (<c>status</c>).
/// </summary>
public sealed class EspnSchedule
{
    /// <summary>The league's current matchup period; null when the payload names none.</summary>
    public int? CurrentMatchupPeriod { get; init; }

    public IReadOnlyList<EspnScheduleEntry> Entries { get; init; } = [];
}

/// <summary>
/// One pairing of a matchup period. A bye has a home side only, so the away team id is null.
/// </summary>
public sealed class EspnScheduleEntry
{
    public int MatchupPeriodId { get; init; }
    public int? HomeTeamId { get; init; }
    public int? AwayTeamId { get; init; }
    public EspnSidePoints HomePoints { get; init; }
    public EspnSidePoints AwayPoints { get; init; }

    /// <summary>"HOME", "AWAY", "TIE" or "UNDECIDED"; null when ESPN sends none.</summary>
    public string? Winner { get; init; }
}

/// <summary>A side's points as ESPN sends them; <see cref="EspnScore"/> reads them.</summary>
public readonly record struct EspnSidePoints(decimal? Total, decimal? Live);

public sealed class EspnTeamSummary
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("abbrev")]
    public string? Abbrev { get; set; }

    [JsonPropertyName("owners")]
    public List<string>? Owners { get; set; }
}

public sealed class EspnMember
{
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("isLeagueManager")]
    public bool IsLeagueManager { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }
}

public sealed class EspnRosterPlayer
{
    public string EspnId { get; init; } = "";
    public string FullName { get; init; } = "";
    public string Position { get; init; } = ""; // e.g., "RB"
    public string ProTeam { get; init; } = ""; // e.g., "SF"

    /// <summary>mRoster <c>entry.lineupSlotId</c>; null when the entry did not carry one.</summary>
    public int? LineupSlotId { get; init; }

    public override string ToString() => $"ESPN ID: {EspnId} {FullName} ({Position} - {ProTeam})";
}

public sealed class EspnTeamRoster
{
    public string TeamId { get; set; } = "0";
    public string TeamName { get; set; } = "";
    public string? Owner { get; set; } = "";

    /// <summary>
    /// Owner SWID(s) for this team, threaded up from the league-website metadata (a list, to carry
    /// co-owners). These are the team's ESPN owner identity tokens; the ownership service compares
    /// them against the caller's <c>Espn.Swid</c>. See docs/adr/0005.
    /// </summary>
    public IReadOnlyList<string> OwnerSwids { get; set; } = Array.Empty<string>();
    public List<EspnRosterPlayer> Players { get; set; } = new();

    /// <summary>mTeam <c>record.overall</c> values; each null when the payload did not report it.</summary>
    public int? Wins { get; set; }
    public int? Losses { get; set; }
    public int? Ties { get; set; }
    public decimal? PointsFor { get; set; }

    public override string ToString() => $"{Owner} {TeamName} ({TeamId}): {Players.Count} players";
}

public sealed class EspnLeagueWebsite
{
    public int? GameId { get; set; }
    public int? Id { get; set; }
    public int? SeasonId { get; set; }
    public EspnMember[]? Members { get; set; }
    public EspnTeamStub[]? Teams { get; set; }
    public EspnSettings? Settings { get; set; }

    /// <summary>Lineup slot id -> count from mSettings; null when the payload had none.</summary>
    public Dictionary<string, int>? LineupSlotCounts => Settings?.RosterSettings?.LineupSlotCounts;
}

public sealed class EspnTeamStub
{
    public int Id { get; set; } // 1..N
    public string? Abbrev { get; set; } // e.g. "STON"
    public string? Name { get; set; } // the team's full name
    public string[]? Owners { get; set; } // array of SWIDs
    public int? PlayoffSeed { get; set; }
}

// Root envelope if you need more fields later.
// If your client already isolates "transactions", you can deserialize straight to List<EspnTransaction>.
public sealed class EspnTransactionsEnvelope
{
    [JsonPropertyName("transactions")]
    public List<EspnTransaction>? Transactions { get; set; }
}

public sealed class EspnTransaction
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("type")]
    public string Type { get; set; } = ""; // "WAIVER" | "FREEAGENT" | "ROSTER" | "TRADE_*" etc.

    [JsonPropertyName("status")]
    public string Status { get; set; } = ""; // "EXECUTED" | "FAILED_*" | etc.

    [JsonPropertyName("executionType")]
    public string? ExecutionType { get; set; } // "PROCESS" | "EXECUTE" | null

    [JsonPropertyName("isPending")]
    public bool? IsPending { get; set; }

    [JsonPropertyName("teamId")]
    public int? TeamId { get; set; } // team that executed the txn

    [JsonPropertyName("bidAmount")]
    public int? BidAmount { get; set; } // FAAB bid (for WAIVER)

    [JsonPropertyName("proposedDate")]
    public long? ProposedDateMs { get; set; }

    [JsonPropertyName("processDate")]
    public long? ProcessDateMs { get; set; }

    [JsonPropertyName("memberId")]
    public string? MemberId { get; set; }

    [JsonPropertyName("scoringPeriodId")]
    public int? ScoringPeriodId { get; set; }

    [JsonPropertyName("items")]
    public List<EspnTransactionItem>? Items { get; set; }
}

public sealed class EspnTransactionItem
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = ""; // "ADD" | "DROP" | "LINEUP" etc.

    [JsonPropertyName("playerId")]
    public long PlayerId { get; set; } // may be negative for some ESPN placeholders/DST

    [JsonPropertyName("fromTeamId")]
    public int? FromTeamId { get; set; }

    [JsonPropertyName("toTeamId")]
    public int? ToTeamId { get; set; }

    [JsonPropertyName("fromLineupSlotId")]
    public int? FromLineupSlotId { get; set; }

    [JsonPropertyName("toLineupSlotId")]
    public int? ToLineupSlotId { get; set; }
}

/// <summary>The kona_player_info envelope: the player pool entries the filter selected.</summary>
public sealed class EspnPlayerPoolEnvelope
{
    [JsonPropertyName("players")]
    public List<EspnPoolPlayer>? Players { get; set; }
}

/// <summary>
/// One league's view of a player (kona_player_info). Recorded live in the wiki's
/// issue172-pr2-espn-evidence: <c>waiverProcessDate</c> is set only on WAIVERS entries, and both
/// lock flags turn true once the player's NFL game has kicked off.
/// </summary>
public sealed class EspnPoolPlayer
{
    [JsonPropertyName("id")]
    public long Id { get; set; } // negative for D/ST

    [JsonPropertyName("status")]
    public string? Status { get; set; } // "FREEAGENT" | "WAIVERS" | "ONTEAM"

    [JsonPropertyName("waiverProcessDate")]
    public long? WaiverProcessDate { get; set; } // ms since epoch, UTC

    [JsonPropertyName("lineupLocked")]
    public bool LineupLocked { get; set; }

    [JsonPropertyName("rosterLocked")]
    public bool RosterLocked { get; set; }

    [JsonPropertyName("player")]
    public EspnPoolPlayerInfo? Player { get; set; }
}

/// <summary>The player details on a kona_player_info entry, used to map it to a canonical player.</summary>
public sealed class EspnPoolPlayerInfo
{
    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("defaultPositionId")]
    public int DefaultPositionId { get; set; }

    [JsonPropertyName("proTeamId")]
    public int ProTeamId { get; set; }
}
