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
}

public sealed class EspnStatus
{
    [JsonPropertyName("currentMatchupPeriod")]
    public int CurrentMatchupPeriod { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("latestScoringPeriod")]
    public int LatestScoringPeriod { get; set; }
}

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

public sealed class EspnLeagueWithRosters
{
    [JsonPropertyName("teams")]
    public List<EspnTeam>? Teams { get; set; }
}

public sealed class EspnTeam
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("nickname")]
    public string? Nickname { get; set; }

    [JsonPropertyName("owners")]
    public List<string>? Owners { get; set; }

    [JsonPropertyName("roster")]
    public EspnRoster? Roster { get; set; }
}

public sealed class EspnRoster
{
    [JsonPropertyName("entries")]
    public List<EspnRosterEntry>? Entries { get; set; }
}

public sealed class EspnRosterEntry
{
    [JsonPropertyName("playerId")]
    public long? PlayerId { get; set; }
}

public sealed class EspnRosterPlayer
{
    public string EspnId { get; init; } = "";
    public string FullName { get; init; } = "";
    public string Position { get; init; } = ""; // e.g., "RB"
    public string ProTeam { get; init; } = ""; // e.g., "SF"

    public override string ToString() => $"ESPN ID: {EspnId} {FullName} ({Position} - {ProTeam})";
}

public sealed class EspnTeamRoster
{
    public string TeamId { get; set; } = "0";
    public string TeamName { get; set; } = "";
    public string? Owner { get; set; } = "";
    public List<EspnRosterPlayer> Players { get; set; } = new();

    public override string ToString() => $"{Owner} {TeamName} ({TeamId}): {Players.Count} players";
}

// Root of mRoster and other league views
public sealed class EspnLeagueEnvelope
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("seasonId")]
    public int? SeasonId { get; set; }

    [JsonPropertyName("settings")]
    public EspnLeagueSettings? Settings { get; set; }

    [JsonPropertyName("teams")]
    public List<EspnTeamNode>? Teams { get; set; }
}

public sealed class EspnLeagueSettings
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public sealed class EspnTeamNode
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("nickname")]
    public string? Nickname { get; set; }

    // Owners array shows up in some views (not required for mapping, but handy for Owner display)
    [JsonPropertyName("owners")]
    public List<string>? Owners { get; set; }

    [JsonPropertyName("roster")]
    public EspnRosterNode? Roster { get; set; }
}

public sealed class EspnRosterNode
{
    [JsonPropertyName("entries")]
    public List<EspnRosterEntryNode>? Entries { get; set; }
}

public sealed class EspnRosterEntryNode
{
    [JsonPropertyName("playerId")]
    public long? PlayerId { get; set; }
}

public sealed class EspnLeagueWebsite
{
    public int? GameId { get; set; }
    public int? Id { get; set; }
    public int? SeasonId { get; set; }
    public EspnMember[]? Members { get; set; }
    public EspnTeamStub[]? Teams { get; set; }
    public EspnSettings? Settings { get; set; }
}

public sealed class EspnTeamStub
{
    public int Id { get; set; } // 1..N
    public string? Abbrev { get; set; } // e.g. "STON"
    public string[]? Owners { get; set; } // array of SWIDs
}

public enum EspnWaiverType
{
    Unknown = 0,
    FAAB,
    Priority,
    FreeAgent,
}

public enum EspnWaiverStatus
{
    Unknown = 0,
    Pending,
    Executed,
    Failed,
    Cancelled,
}

public sealed class EspnWaiver
{
    public string EspnId { get; init; } = ""; // ESPN player id (stringified)
    public string? FullName { get; init; }
    public string? Position { get; init; }
    public string? ProTeam { get; init; }

    public string? FromTeamId { get; init; } // null if free agent
    public string? ToTeamId { get; init; }

    public EspnWaiverType Type { get; init; } = EspnWaiverType.Unknown;
    public EspnWaiverStatus Status { get; init; } = EspnWaiverStatus.Unknown;

    public int? Bid { get; init; } // FAAB dollars (if applicable)
    public DateTimeOffset? ExecutedAtUtc { get; init; }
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
