using System.Globalization;
using System.Text.Json;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// A league's ratings, keyed by <see cref="NflCodes.NormalizePositionClass"/> class.
/// </summary>
public sealed record EspnPositionRatings(IReadOnlyDictionary<string, EspnRatedPosition> ByPosition)
{
    // The opponent's numbers against one rated position. A table that leaves a defense out is bad.
    internal OpponentDefense Against(int proTeamId, string opponent, string position)
    {
        var rated = ByPosition[position];
        return rated.ByOpponent.TryGetValue(proTeamId, out var rating)
            ? new OpponentDefense(opponent, rating.Rank, rating.PointsAllowed, rated.Average)
            : throw new JsonException($"ESPN ratings have no {position} rank for {opponent}.");
    }
}

/// <summary>One position's ratings, keyed by the defense's ESPN pro team id.</summary>
public sealed record EspnRatedPosition(
    double? Average,
    IReadOnlyDictionary<int, EspnDefenseRating> ByOpponent
);

/// <summary>A defense's rank and the points a game it allows to one position.</summary>
public sealed record EspnDefenseRating(int Rank, double? PointsAllowed);

/// <summary>The process-wide memory of each league's position ratings.</summary>
public sealed class EspnDefenseRankCache(TimeProvider clock)
{
    public static readonly TimeSpan RatingsFor = TimeSpan.FromHours(1);
    public static readonly TimeSpan RatingsFailureFor = TimeSpan.FromMinutes(1);

    internal TtlCache<EspnPositionRatings> Ratings { get; } = new(clock);
}

/// <summary>
/// ESPN's side of <see cref="DefenseRanks"/>: the league's <c>positionAgainstOpponent</c> ratings,
/// each team's opponent from the pro-team schedule, and the NFL week the bye weeks use. The ratings
/// read needs the league cookies and goes through its own <see cref="ClientName"/> HTTP client (no
/// retries, no circuit breaker), so it never touches the league reads' "espn" client. Ratings are
/// kept an hour and a failed read a minute; a read the caller cancelled is never remembered.
/// </summary>
public sealed class EspnDefenseRankReader(
    IHttpClientFactory http,
    EspnDefenseRankCache cache,
    SleeperLeagueReader nfl,
    EspnProTeamScheduleReader schedules
)
{
    public const string ClientName = "espn-ranks";

    // QB, RB, WR, TE, K and D/ST: the positions ESPN rates.
    private static readonly int[] RatedPositionIds = [1, 2, 3, 4, 5, 16];

    /// <summary>The rated positions, as <see cref="NflCodes.NormalizePositionClass"/> classes.</summary>
    internal static readonly HashSet<string> RatedPositions = RatedPositionIds
        .Select(PositionClass)
        .ToHashSet();

    private static string PositionClass(int id) =>
        NflCodes.NormalizePositionClass(EspnPlayerCodes.Position(id));

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // One player is enough: the view answers the whole ratings table whatever the filter. ESPN
    // answers 400 to a limit without a sort.
    private const string OnePlayer =
        """{"players":{"limit":1,"sortPercOwned":{"sortPriority":1,"sortAsc":false}}}""";

    internal Task<DefenseRanks> GetAsync(int season, string leagueId, CancellationToken ct) =>
        ReadTimeout.AsFailureAsync(
            () => ReadAsync(season, leagueId, ct),
            $"ESPN league {leagueId} defense ranks",
            ct
        );

    private async Task<DefenseRanks> ReadAsync(int season, string leagueId, CancellationToken ct)
    {
        if (await CurrentWeekAsync(ct).ConfigureAwait(false) is not var (year, week))
            return DefenseRanks.NotOffered;

        var schedule = await schedules.GetAsync(year, ct).ConfigureAwait(false);
        var ratings = await RatingsAsync(season, leagueId, ct).ConfigureAwait(false);
        return Join(schedule, week, ratings);
    }

    /// <summary>
    /// The NFL season and its current week; null outside the regular season. Throws when the season
    /// cannot be read.
    /// </summary>
    internal async Task<(int Year, int Week)?> CurrentWeekAsync(CancellationToken ct)
    {
        if (
            await nfl.GetNflSeasonAsync(ct).ConfigureAwait(false) is not { } state
            || !int.TryParse(state.Season, CultureInfo.InvariantCulture, out var year)
        )
            throw new InvalidOperationException("The NFL season could not be read.");
        return state.RegularSeasonWeek is int week ? (year, week) : null;
    }

    /// <summary>The league's position ratings, through the one cache every caller shares.</summary>
    internal Task<EspnPositionRatings> RatingsAsync(
        int season,
        string leagueId,
        CancellationToken ct
    ) =>
        cache.Ratings.GetOrLoadAsync(
            $"{season}:{leagueId}",
            () =>
                ReadTimeout.AsFailureAsync(
                    () => LoadAsync(season, leagueId, ct),
                    $"ESPN league {leagueId} position ratings",
                    ct
                ),
            _ => EspnDefenseRankCache.RatingsFor,
            EspnDefenseRankCache.RatingsFailureFor,
            ReadTimeout.Remember(ct)
        );

    private static DefenseRanks Join(
        EspnProTeamSchedule schedule,
        int week,
        EspnPositionRatings ratings
    )
    {
        var byTeam = new Dictionary<string, IReadOnlyDictionary<string, OpponentDefense>>(
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var team in schedule.Teams)
        {
            var ranks = RanksAgainst(schedule.OpponentOf(team, week), ratings);
            foreach (var spelling in NflCodes.TeamSpellings(team))
                byTeam[spelling] = ranks;
        }
        return new DefenseRanks(byTeam);
    }

    // No opponent is a bye: the team is listed with no ranks.
    private static Dictionary<string, OpponentDefense> RanksAgainst(
        EspnOpponent? opponent,
        EspnPositionRatings ratings
    )
    {
        var ranks = new Dictionary<string, OpponentDefense>(StringComparer.OrdinalIgnoreCase);
        if (opponent is null)
            return ranks;
        foreach (var position in ratings.ByPosition.Keys)
        {
            var defense = ratings.Against(opponent.ProTeamId, opponent.Code, position);
            foreach (var spelling in NflCodes.PositionSpellings(position))
                ranks[spelling] = defense;
        }
        return ranks;
    }

    private async Task<EspnPositionRatings> LoadAsync(
        int season,
        string leagueId,
        CancellationToken ct
    )
    {
        var url =
            $"apis/v3/games/ffl/seasons/{season}/segments/0/leagues/{leagueId}?view=kona_player_info";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("X-Fantasy-Filter", OnePlayer);
        using var res = await http.CreateClient(ClientName)
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var envelope = await JsonSerializer
            .DeserializeAsync<EspnPositionRatingsEnvelope>(stream, Json, ct)
            .ConfigureAwait(false);
        return Decode(envelope);
    }

    private static EspnPositionRatings Decode(EspnPositionRatingsEnvelope? envelope)
    {
        var table = envelope?.PositionAgainstOpponent?.PositionalRatings;
        var byPosition = new Dictionary<string, EspnRatedPosition>();
        foreach (var id in RatedPositionIds)
        {
            var rating = table?.GetValueOrDefault(id.ToString(CultureInfo.InvariantCulture));
            var opponents = rating?.RatingsByOpponent;
            if (opponents is null || opponents.Count == 0)
                throw new JsonException($"ESPN ratings have no table for position {id}.");
            var position = PositionClass(id);
            byPosition[position] = new EspnRatedPosition(
                rating!.Average,
                opponents
                    .Where(o => o.Value.Rank > 0)
                    .ToDictionary(
                        o => int.Parse(o.Key, CultureInfo.InvariantCulture),
                        o => new EspnDefenseRating(o.Value.Rank, o.Value.Average)
                    )
            );
        }
        return new EspnPositionRatings(byPosition);
    }
}

internal sealed class EspnPositionRatingsEnvelope
{
    public EspnPositionAgainstOpponent? PositionAgainstOpponent { get; set; }
}

internal sealed class EspnPositionAgainstOpponent
{
    public Dictionary<string, EspnPositionalRating>? PositionalRatings { get; set; }
}

internal sealed class EspnPositionalRating
{
    public double? Average { get; set; }
    public Dictionary<string, EspnOpponentRating>? RatingsByOpponent { get; set; }
}

internal sealed class EspnOpponentRating
{
    public int Rank { get; set; }
    public double? Average { get; set; }
}
