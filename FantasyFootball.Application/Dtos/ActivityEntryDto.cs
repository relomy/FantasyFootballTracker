namespace FantasyFootball.Application.Dtos;

/// <summary>
/// One transaction of a league's Recent activity feed (GLOSSARY "Activity entry"): a waiver claim,
/// free-agent add, drop, trade or commissioner move that is complete or pending.
/// </summary>
/// <param name="Id">The provider's transaction id.</param>
/// <param name="At">When it happened: Sleeper's <c>status_updated</c>, else <c>created</c>.</param>
/// <param name="Type"><see cref="ActivityTypes"/>.</param>
/// <param name="Status"><see cref="ActivityStatuses"/>.</param>
/// <param name="Moves">The player moves, never empty unless a trade moved only draft picks.</param>
/// <param name="BidAmount">The FAAB bid of a waiver claim, else null.</param>
/// <param name="Picks">The draft picks a trade moved, else null.</param>
public sealed record ActivityEntryDto(
    string Id,
    DateTimeOffset At,
    string Type,
    string Status,
    IReadOnlyList<ActivityMoveDto> Moves,
    decimal? BidAmount = null,
    IReadOnlyList<ActivityPickDto>? Picks = null
);

/// <summary>One player added to or dropped from a team. In a trade, <c>FromTeamId</c> is the giver.</summary>
public sealed record ActivityMoveDto(
    string Kind,
    PlayerDto Player,
    string TeamId,
    string TeamName,
    string? FromTeamId = null
);

/// <summary>A draft pick a trade moved from one team to another.</summary>
public sealed record ActivityPickDto(int Season, int Round, string FromTeamId, string ToTeamId);

public static class ActivityTypes
{
    public const string WaiverClaim = "waiverClaim";
    public const string FreeAgentAdd = "freeAgentAdd";
    public const string Drop = "drop";
    public const string Trade = "trade";
    public const string Commissioner = "commissioner";
}

public static class ActivityStatuses
{
    public const string Complete = "complete";
    public const string Pending = "pending";
}

public static class ActivityMoveKinds
{
    public const string Add = "add";
    public const string Drop = "drop";
}
