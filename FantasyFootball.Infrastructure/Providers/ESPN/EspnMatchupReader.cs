using System.Globalization;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The league's current matchup period and the team a viewer's team plays in it. A null
/// <see cref="Period"/> means ESPN named no period; a null <see cref="OpponentTeamId"/> means no
/// pairing (a bye, an unknown team, no entry).
/// </summary>
public readonly record struct EspnPairing(int? Period, int? OpponentTeamId);

/// <summary>Finds a team's opponent in the league's current matchup period (GLOSSARY "Matchup").</summary>
public sealed class EspnMatchupReader(
    IEspnScheduleReader schedules,
    IOptions<EspnOptions> options,
    ILogger<EspnMatchupReader> logger
)
{
    public async Task<EspnPairing> ReadPairingAsync(
        string leagueId,
        string teamId,
        CancellationToken ct
    )
    {
        var schedule = await ReadScheduleAsync(leagueId, ct).ConfigureAwait(false);
        if (schedule.CurrentMatchupPeriod is not int period)
            return default;

        return int.TryParse(teamId, NumberStyles.None, CultureInfo.InvariantCulture, out var mine)
            ? new EspnPairing(period, EspnMatchups.OpponentOf(schedule, period, mine))
            : new EspnPairing(period, null);
    }

    private async Task<EspnSchedule> ReadScheduleAsync(string leagueId, CancellationToken ct)
    {
        try
        {
            return await schedules
                .ReadAsync(options.Value.Season, leagueId, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN schedule read failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN schedule for league {leagueId} could not be loaded.",
                ex
            );
        }
    }
}
