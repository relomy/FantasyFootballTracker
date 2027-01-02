using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.WaiverRanks;

namespace FantasyFootball.Application.Trending;

public sealed record TrendingSignalEntry(string PlayerId, int Count);

public interface ITrendingSignalSource
{
    Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
        string activityType,
        int lookbackHours,
        int limit,
        CancellationToken ct = default
    );
}

public interface ITrendingClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemTrendingClock : ITrendingClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}

public sealed record TrendingQuery(int LookbackHours = 24, int Limit = 25)
{
    // Single source for the allowed lookbacks; the check and the message both read it.
    private static readonly int[] AllowedLookbackHours = [4, 24, 168];

    public static TrendingQuery Normalize(TrendingQuery query)
    {
        if (!AllowedLookbackHours.Contains(query.LookbackHours))
            throw new ArgumentOutOfRangeException(
                nameof(query),
                query.LookbackHours,
                $"LookbackHours must be one of {string.Join(", ", AllowedLookbackHours)}."
            );

        return query with
        {
            Limit = Math.Clamp(query.Limit, 1, 100),
        };
    }
}

/// <summary>
/// One configured league's answer about a trending player: its League availability, and the owning
/// team when Owned. The team's id lets the web match the league's Viewing-as team (docs/adr/0005
/// decision 5). Built only through <see cref="For"/>, so no other verdict names a team.
/// </summary>
public sealed record TrendingLeagueDto
{
    [JsonConstructor]
    private TrendingLeagueDto(
        string provider,
        string leagueId,
        string leagueName,
        LeagueAvailabilityDto leagueAvailability,
        string? teamId,
        string? teamName
    )
    {
        Provider = provider;
        LeagueId = leagueId;
        LeagueName = leagueName;
        LeagueAvailability = leagueAvailability;
        TeamId = teamId;
        TeamName = teamName;
    }

    public static TrendingLeagueDto For(LeagueRef league, LeagueAvailability verdict)
    {
        var team = (verdict as LeagueAvailability.Owned)?.Team.Team;
        return new(
            league.Provider,
            league.LeagueId,
            league.LeagueName,
            LeagueAvailabilityDto.From(verdict),
            team?.TeamId,
            team?.Name
        );
    }

    public string Provider { get; }
    public string LeagueId { get; }
    public string LeagueName { get; }
    public LeagueAvailabilityDto LeagueAvailability { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TeamId { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TeamName { get; }
}

// Ownership is null until the trending result is enriched across configured leagues; the enrichment
// is layered on separately so trending caching and ownership freshness stay independent.
public sealed record TrendingPlayerDto(
    PlayerDetail Player,
    int ActivityCount,
    IReadOnlyList<TrendingLeagueDto>? Ownership = null
);

public sealed record TrendingSectionDto(
    string ActivityType,
    int LookbackHours,
    int Limit,
    IReadOnlyList<TrendingPlayerDto> Items,
    DateTimeOffset? FetchedAtUtc,
    bool IsStale,
    bool IsUnavailable,
    bool IsPartial,
    int OmittedCount,
    string? Message
);

public sealed record TrendingPlayersDto(
    TrendingQuery Query,
    TrendingSectionDto Adds,
    TrendingSectionDto Drops
);
