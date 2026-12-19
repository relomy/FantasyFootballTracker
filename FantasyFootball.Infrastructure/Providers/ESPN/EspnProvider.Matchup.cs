using System.Globalization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Espn;

// The viewer's Matchup (GLOSSARY): the opponent in the league's current matchup period.
public sealed partial class EspnProvider
{
    public async Task<MatchupDto> GetMatchupAsync(
        string leagueId,
        string teamId,
        CancellationToken ct = default
    )
    {
        var schedule = await ReadScheduleAsync(leagueId, ct).ConfigureAwait(false);
        if (schedule.CurrentMatchupPeriod is not int period)
            return MatchupDto.None();
        if (
            !int.TryParse(teamId, NumberStyles.None, CultureInfo.InvariantCulture, out var mine)
            || EspnMatchups.OpponentOf(schedule, period, mine) is not { } opponentId
        )
            return MatchupDto.None(period);

        var rosters = await GetRostersAsync(leagueId, ct).ConfigureAwait(false);
        var opponent = rosters.Teams.FirstOrDefault(t =>
            t.Team.TeamId == opponentId.ToString(CultureInfo.InvariantCulture)
        );
        if (opponent is null)
            return MatchupDto.None(period);

        return MatchupDto.Paired(
            period,
            new TeamDto(opponent.Team.TeamId, opponent.Team.Name, opponent.Team.Owner),
            opponent.Players.Where(p => p.Slot == RosterSlot.Starter).ToList()
        );
    }

    private async Task<EspnSchedule> ReadScheduleAsync(string leagueId, CancellationToken ct)
    {
        try
        {
            return await client.GetScheduleAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN GetScheduleAsync failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN schedule for league {leagueId} could not be loaded.",
                ex
            );
        }
    }
}
