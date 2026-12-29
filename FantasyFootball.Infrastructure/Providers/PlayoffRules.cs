using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers;

/// <summary>Where a bracket's games and rounds stand in time, the same for every provider.</summary>
internal static class PlayoffRules
{
    /// <summary>
    /// Final once there is a winner or the week is past. Live in the current week once there is a
    /// score; a bye has nobody to play, so it is never in progress.
    /// </summary>
    public static PlayoffStatus GameStatus(
        bool hasWinner,
        int period,
        int currentPeriod,
        bool scored,
        bool isBye
    )
    {
        if (hasWinner || period < currentPeriod)
            return PlayoffStatus.Final;
        return period == currentPeriod && scored && !isBye
            ? PlayoffStatus.Live
            : PlayoffStatus.Upcoming;
    }

    /// <summary>The one status of a round's games, byes left out; Live when they differ.</summary>
    public static PlayoffStatus RoundStatus(IEnumerable<PlayoffStatus> games) =>
        games.Distinct().ToList() is [var only] ? only : PlayoffStatus.Live;

    public static bool ThisWeek(bool isBye, int period, int currentPeriod, PlayoffStatus status) =>
        !isBye && period == currentPeriod && status != PlayoffStatus.Final;
}
