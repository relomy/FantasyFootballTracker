using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Players;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// ESPN's <see cref="INextMatchupSource"/>: the game from the public pro-team schedule, the ranks
/// from the first configured ESPN league's ratings, on the read and cache This week uses
/// (<see cref="EspnDefenseRankReader"/>). Ratings are read only for a team that has a game left.
/// </summary>
public sealed partial class EspnNextMatchupSource(
    EspnDefenseRankReader ranks,
    EspnProTeamScheduleReader schedules,
    IOptions<LeaguesOptions> leagues,
    IOptions<EspnOptions> options,
    TimeProvider clock,
    ILogger<EspnNextMatchupSource> logger
) : INextMatchupSource
{
    // ESPN rates these and no others.
    private static readonly HashSet<string> Rated = ["QB", "RB", "WR", "TE", "K", "DEF"];

    public async Task<Checked<NextMatchup?, DefenseRankReason>?> GetAsync(
        string? nflTeam,
        string? position,
        CancellationToken ct
    )
    {
        var league = leagues
            .Value.GetAll()
            .FirstOrDefault(l => l.Provider.Equals("espn", StringComparison.OrdinalIgnoreCase));
        if (league is null)
            return null;
        var team = NflCodes.NormalizeTeam(nflTeam);
        var rated = NflCodes.NormalizePositionClass(position);
        if (team.Length == 0 || !Rated.Contains(rated))
            return Known(null);
        try
        {
            return await ReadTimeout
                .AsFailureAsync(
                    () => ReadAsync(league.LeagueId, team, rated, ct),
                    "the next matchup",
                    ct
                )
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUnavailable(logger, ex);
            return Checked<NextMatchup?, DefenseRankReason>.Unknown(DefenseRankReason.ReadFailed);
        }
    }

    private async Task<Checked<NextMatchup?, DefenseRankReason>?> ReadAsync(
        string leagueId,
        string team,
        string position,
        CancellationToken ct
    )
    {
        if (await ranks.CurrentWeekAsync(ct).ConfigureAwait(false) is not var (year, current))
            return null;

        var schedule = await schedules.GetAsync(year, ct).ConfigureAwait(false);
        if (!schedule.Teams.Contains(team))
            return Checked<NextMatchup?, DefenseRankReason>.Unknown(
                DefenseRankReason.TeamUnmatched
            );
        if (schedule.NextGameWeek(team, current, clock.GetUtcNow()) is not { } week)
            return Known(null);

        var opponent = schedule.OpponentOf(team, week)
            ?? throw new InvalidOperationException($"ESPN names no opponent for {team}.");
        var ratings = await ranks
            .RatingsAsync(options.Value.Season, leagueId, ct)
            .ConfigureAwait(false);
        var bye = schedule.ByeWeeks.GetValueOrDefault(team);
        return Known(
            new NextMatchup(
                week,
                week - current,
                bye >= current && bye < week,
                ratings.Against(opponent.ProTeamId, opponent.Code, position)
            )
        );
    }

    private static Checked<NextMatchup?, DefenseRankReason> Known(NextMatchup? matchup) =>
        Checked<NextMatchup?, DefenseRankReason>.Of(matchup);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The next matchup is unavailable.")]
    private static partial void LogUnavailable(ILogger logger, Exception ex);
}
