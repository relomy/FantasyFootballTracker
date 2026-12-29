using System.Runtime.CompilerServices;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Application.Players;

/// <summary>
/// The one enrichment step that sets each player's <see cref="PlayerDto.OpponentDefense"/>
/// (GLOSSARY.md "Defense rank") on a roster or a matchup. Ranks only decorate a response: a failed
/// read, or one slower than <see cref="Limit"/>, leaves every player unknown (read failed), never a
/// failed response (docs/adr/0004). Cancellation still propagates.
/// </summary>
public static partial class RosterDefenseRanks
{
    /// <summary>The longest a response waits for ranks. A slower read carries on to fill the cache.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);

    // A remembered failure rethrows the same exception, which is logged in full only once.
    private static readonly ConditionalWeakTable<Exception, object> Logged = [];

    public static async Task<RosterDto> AttachAsync(
        RosterDto roster,
        IFantasyProvider provider,
        TimeProvider clock,
        ILogger logger,
        CancellationToken ct
    )
    {
        var ranks = await ReadAsync(provider, roster.LeagueId, clock, logger, ct);
        return roster.MapPlayers(p => Attach(p, ranks));
    }

    public static async Task<MatchupDto> AttachAsync(
        MatchupDto matchup,
        IFantasyProvider provider,
        string leagueId,
        TimeProvider clock,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (matchup.Starters.Count == 0)
            return matchup;
        var ranks = await ReadAsync(provider, leagueId, clock, logger, ct);
        return matchup.MapStarters(p => Attach(p, ranks));
    }

    private static PlayerDto Attach(PlayerDto player, DefenseRanks ranks) =>
        player with
        {
            OpponentDefense = ranks.Against(player.NflTeam, player.Position),
        };

    private static async Task<DefenseRanks> ReadAsync(
        IFantasyProvider provider,
        string leagueId,
        TimeProvider clock,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            var read = provider.GetDefenseRanksAsync(leagueId, ct);
            // An abandoned read's failure is observed here; nothing else waits for it.
            _ = read.ContinueWith(
                t => t.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default
            );
            return await read.WaitAsync(Limit, clock, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (Logged.TryAdd(ex, leagueId))
                LogRanksUnavailable(logger, ex, leagueId);
            else
                LogRanksStillUnavailable(logger, leagueId);
            return DefenseRanks.Failed;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Defense ranks unavailable for league {LeagueId}."
    )]
    private static partial void LogRanksUnavailable(ILogger logger, Exception ex, string leagueId);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Defense ranks still unavailable for league {LeagueId}."
    )]
    private static partial void LogRanksStillUnavailable(ILogger logger, string leagueId);
}
