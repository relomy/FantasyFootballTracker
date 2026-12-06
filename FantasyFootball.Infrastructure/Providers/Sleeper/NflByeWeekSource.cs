using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// The NFL bye weeks (#36): each team's <c>byeWeek</c> from ESPN's public pro-team schedule, the
/// same read and cache the kickoff guard uses (<see cref="EspnProTeamScheduleReader"/>), joined to a
/// player's NFL team by the crosswalk's team code. The current week and season come from Sleeper's
/// NFL state, which names a current week only in the regular season. A failed read, a timeout
/// included, answers <see cref="ByeWeeks.Unknown"/>, so a bye week only decorates a response
/// (docs/adr/0004). Cancellation propagates.
/// </summary>
public sealed class NflByeWeekSource(
    SleeperLeagueReader sleeper,
    EspnProTeamScheduleReader schedules,
    ILogger<NflByeWeekSource> logger
) : IByeWeekSource
{
    public async Task<ByeWeeks> GetAsync(CancellationToken ct = default)
    {
        try
        {
            if (
                await sleeper.GetStateAsync(ct).ConfigureAwait(false) is not { } state
                || !int.TryParse(state.season, out var year)
            )
                return ByeWeeks.Unknown;
            var schedule = await schedules.GetAsync(year, ct).ConfigureAwait(false);
            return new ByeWeeks(
                schedule.ByeWeekOf,
                state.season_type == "regular" ? state.week : null
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN bye weeks unavailable; none are shown.");
            return ByeWeeks.Unknown;
        }
    }
}
