using System.Text.Json;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Players;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// ESPN's public NFL pro-team schedule (<c>?view=proTeamSchedules_wl</c>): every team's games by
/// week, each with a kickoff instant. No credentials are needed or sent: it reads through its own
/// <see cref="ClientName"/> HTTP client, apart from the league reads'. The whole season is about 109 KB.
/// A read is kept <see cref="ScheduleFor"/> in the process-wide cache this singleton holds. A failed
/// read, a timeout included, is remembered for <see cref="ScheduleFailureFor"/> and rethrown, so a
/// down feed is fetched once per window. A read the caller cancelled is never remembered.
/// </summary>
public sealed class EspnProTeamScheduleReader(IHttpClientFactory http, TimeProvider clock)
{
    public const string ClientName = "espn-schedule";

    public static readonly TimeSpan ScheduleFor = TimeSpan.FromHours(1);
    public static readonly TimeSpan ScheduleFailureFor = TimeSpan.FromSeconds(10);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TtlCache<EspnProTeamSchedule> _seasons = new(clock);

    /// <summary>The season's schedule. Throws when the read fails or the payload is not a schedule.</summary>
    internal Task<EspnProTeamSchedule> GetAsync(int season, CancellationToken ct) =>
        _seasons.GetOrLoadAsync(
            $"{season}",
            () =>
                ReadTimeout.AsFailureAsync(
                    () => LoadAsync(season, ct),
                    $"the {season} ESPN pro-team schedule",
                    ct
                ),
            _ => ScheduleFor,
            ScheduleFailureFor,
            ReadTimeout.Remember(ct)
        );

    private async Task<EspnProTeamSchedule> LoadAsync(int season, CancellationToken ct)
    {
        var url = $"apis/v3/games/ffl/seasons/{season}?view=proTeamSchedules_wl";
        using var res = await http.CreateClient(ClientName)
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var envelope = await JsonSerializer
            .DeserializeAsync<EspnProTeamScheduleEnvelope>(stream, Json, ct)
            .ConfigureAwait(false);
        return EspnProTeamSchedule.From(
            envelope?.Settings?.ProTeams
                ?? throw new JsonException(
                    "ESPN proTeamSchedules_wl payload has no settings.proTeams."
                )
        );
    }
}

/// <summary>One game's kickoff; <paramref name="TimeToBeDecided"/> means ESPN's time is a placeholder.</summary>
internal sealed record EspnKickoff(DateTimeOffset At, bool TimeToBeDecided)
{
    /// <summary>Never true of a placeholder time.</summary>
    public bool HasPassed(DateTimeOffset now) => !TimeToBeDecided && At <= now;
}

/// <summary>A game's other team: ESPN's pro team id and its <see cref="NflCodes.NormalizeTeam"/> code.</summary>
internal sealed record EspnOpponent(int ProTeamId, string Code);

/// <summary>
/// Each NFL team's kickoff and opponent by week and its bye week, found by team code. ESPN and Sleeper spell some teams
/// differently (ESPN writes Washington "Wsh", Sleeper "WAS"), so both sides are compared by
/// <see cref="NflCodes.NormalizeTeam"/>.
/// </summary>
internal sealed class EspnProTeamSchedule
{
    private readonly Dictionary<(string Team, int Week), EspnKickoff> _kickoffs;

    private readonly Dictionary<(string Team, int Week), EspnOpponent> _opponents;

    private EspnProTeamSchedule(
        Dictionary<(string Team, int Week), EspnKickoff> kickoffs,
        Dictionary<(string Team, int Week), EspnOpponent> opponents,
        Dictionary<string, int> byeWeeks,
        IReadOnlyCollection<string> teams
    )
    {
        _kickoffs = kickoffs;
        _opponents = opponents;
        Teams = teams;
        ByeWeeks = byeWeeks;
    }

    /// <summary>
    /// Each team's bye week by team code, compared ignoring case. A team is listed under ESPN's
    /// spelling and under <see cref="NflCodes.NormalizeTeam"/>'s (Washington as both "WSH"
    /// and "WAS"); a team ESPN gives no bye week is absent.
    /// </summary>
    public IReadOnlyDictionary<string, int> ByeWeeks { get; }

    /// <summary>The team's kickoff in <paramref name="week"/>; null for a bye or a team ESPN does not list.</summary>
    public EspnKickoff? KickoffOf(string team, int week) =>
        _kickoffs.GetValueOrDefault((NflCodes.NormalizeTeam(team), week));

    /// <summary>
    /// The team's first week from <paramref name="week"/> on whose game has not kicked off; null
    /// with no such game.
    /// </summary>
    public int? NextGameWeek(string team, int week, DateTimeOffset now)
    {
        var code = NflCodes.NormalizeTeam(team);
        return _kickoffs
            .Where(k => k.Key.Team == code && k.Key.Week >= week && !k.Value.HasPassed(now))
            .Min(k => (int?)k.Key.Week);
    }

    /// <summary>Every NFL team ESPN lists, by <see cref="NflCodes.NormalizeTeam"/> code.</summary>
    public IReadOnlyCollection<string> Teams { get; }

    /// <summary>Who the team plays in <paramref name="week"/>; null for a bye or a team ESPN does not list.</summary>
    public EspnOpponent? OpponentOf(string team, int week) =>
        _opponents.GetValueOrDefault((NflCodes.NormalizeTeam(team), week));

    internal static EspnProTeamSchedule From(IEnumerable<EspnProTeamDto> proTeams)
    {
        var teams = proTeams.ToList();
        var abbrevById = teams
            .Where(t => t.Abbrev is not null)
            .ToDictionary(t => t.Id, t => NflCodes.NormalizeTeam(t.Abbrev));
        var kickoffs = new Dictionary<(string, int), EspnKickoff>();
        var opponents = new Dictionary<(string, int), EspnOpponent>();
        foreach (var team in teams)
        {
            foreach (var game in team.ProGamesByScoringPeriod?.Values.SelectMany(g => g) ?? [])
            {
                var kickoff = new EspnKickoff(
                    DateTimeOffset.FromUnixTimeMilliseconds(game.Date),
                    game.StartTimeTBD
                );
                foreach (
                    var (id, otherId) in new[]
                    {
                        (game.HomeProTeamId, game.AwayProTeamId),
                        (game.AwayProTeamId, game.HomeProTeamId),
                    }
                )
                {
                    if (!abbrevById.TryGetValue(id, out var abbrev))
                        continue;
                    kickoffs[(abbrev, game.ScoringPeriodId)] = kickoff;
                    if (abbrevById.TryGetValue(otherId, out var other))
                        opponents[(abbrev, game.ScoringPeriodId)] = new(otherId, other);
                }
            }
        }
        return new EspnProTeamSchedule(
            kickoffs,
            opponents,
            ByeWeeksOf(teams),
            abbrevById.Values.Where(a => a.Length > 0).ToHashSet()
        );
    }

    private static Dictionary<string, int> ByeWeeksOf(IEnumerable<EspnProTeamDto> teams)
    {
        var byes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var team in teams)
        {
            if (team.Abbrev is not { } abbrev || team.ByeWeek <= 0)
                continue;
            byes[abbrev] = team.ByeWeek;
            byes[NflCodes.NormalizeTeam(abbrev)] = team.ByeWeek;
        }
        return byes;
    }
}

internal sealed class EspnProTeamScheduleEnvelope
{
    public EspnProTeamScheduleSettings? Settings { get; set; }
}

internal sealed class EspnProTeamScheduleSettings
{
    public List<EspnProTeamDto>? ProTeams { get; set; }
}

internal sealed class EspnProTeamDto
{
    public int Id { get; set; }
    public string? Abbrev { get; set; }

    /// <summary>The team's bye week; 0 or absent when ESPN gives none.</summary>
    public int ByeWeek { get; set; }
    public Dictionary<string, List<EspnProGameDto>>? ProGamesByScoringPeriod { get; set; }
}

internal sealed class EspnProGameDto
{
    /// <summary>Kickoff, epoch milliseconds.</summary>
    public long Date { get; set; }
    public int HomeProTeamId { get; set; }
    public int AwayProTeamId { get; set; }
    public int ScoringPeriodId { get; set; }
    public bool StartTimeTBD { get; set; }
}
