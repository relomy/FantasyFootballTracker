using FantasyFootball.Infrastructure.Caching;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// The process-wide memory of Sleeper reads (a singleton; <see cref="SleeperLeagueReader"/> fills
/// it). Leagues and their rollover are kept <see cref="LeagueFor"/> (a league Sleeper does not know,
/// <see cref="UnknownLeagueFor"/>), the NFL state <see cref="StateFor"/>, each league's transactions
/// <see cref="TransactionsFor"/>, and the NFL schedule <see cref="ScheduleOnGameDayFor"/> on a game
/// day, else <see cref="ScheduleFor"/>.
/// </summary>
public sealed class SleeperCache(TimeProvider clock)
{
    public static readonly TimeSpan LeagueFor = TimeSpan.FromHours(1);
    public static readonly TimeSpan UnknownLeagueFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan StateFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan TransactionsFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ScheduleOnGameDayFor = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan ScheduleFor = TimeSpan.FromHours(1);

    /// <summary>How long a failed schedule read is remembered, so one request reads it once.</summary>
    public static readonly TimeSpan ScheduleFailureFor = TimeSpan.FromSeconds(10);

    /// <summary>Configured league id → its current-season successor.</summary>
    internal TtlCache<string> Rollover { get; } = new(clock);

    /// <summary>Resolved league id → the league payload (name, lineup, waiver settings).</summary>
    internal TtlCache<SleeperLeague?> Leagues { get; } = new(clock);

    internal TtlCache<SleeperState?> State { get; } = new(clock);

    /// <summary>"{resolved league id}:{leg}" → that round's transactions.</summary>
    internal TtlCache<IReadOnlyList<SleeperTransaction>?> Transactions { get; } = new(clock);

    /// <summary>Season → its regular-season games.</summary>
    internal TtlCache<IReadOnlyList<SleeperScheduleGame>> Schedules { get; } = new(clock);

    /// <summary>Season → why its last schedule read failed, for <see cref="ScheduleFailureFor"/>.</summary>
    internal TtlCache<Exception> ScheduleFailures { get; } = new(clock);

    internal static TimeSpan LeagueLifetime(SleeperLeague? league) =>
        league is null ? UnknownLeagueFor : LeagueFor;

    /// <summary>Briefly while any of <paramref name="games"/> is on today's Eastern date.</summary>
    internal TimeSpan ScheduleLifetime(IReadOnlyList<SleeperScheduleGame> games)
    {
        var today = NflTime.EasternDate(clock.GetUtcNow());
        return games.Any(g => g.Day == today) ? ScheduleOnGameDayFor : ScheduleFor;
    }
}
