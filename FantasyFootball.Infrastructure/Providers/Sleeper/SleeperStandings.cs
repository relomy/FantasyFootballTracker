using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

internal static class SleeperStandings
{
    /// <summary>
    /// Copies a roster's overall record and points for onto <paramref name="team"/>. fpts is whole
    /// points and fpts_decimal hundredths; a fraction without fpts is not a total, so it stays null.
    /// </summary>
    public static TeamDto WithStandings(this TeamDto team, SleeperRosterSettings? settings) =>
        team with
        {
            Wins = settings?.wins,
            Losses = settings?.losses,
            Ties = settings?.ties,
            PointsFor = PointsFor(settings),
        };

    private static decimal? PointsFor(SleeperRosterSettings? settings) =>
        settings?.fpts is { } whole ? whole + (settings.fpts_decimal ?? 0) / 100m : null;
}
