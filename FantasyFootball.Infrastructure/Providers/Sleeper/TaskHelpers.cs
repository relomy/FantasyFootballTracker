namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>Awaits reads of different types together.</summary>
internal static class TaskHelpers
{
    public static async Task<(T1, T2, T3)> WhenAll<T1, T2, T3>(
        Task<T1> t1,
        Task<T2> t2,
        Task<T3> t3
    ) =>
        (
            await t1.ConfigureAwait(false),
            await t2.ConfigureAwait(false),
            await t3.ConfigureAwait(false)
        );

    public static async Task<(T1, T2, T3, T4)> WhenAll<T1, T2, T3, T4>(
        Task<T1> t1,
        Task<T2> t2,
        Task<T3> t3,
        Task<T4> t4
    ) =>
        (
            await t1.ConfigureAwait(false),
            await t2.ConfigureAwait(false),
            await t3.ConfigureAwait(false),
            await t4.ConfigureAwait(false)
        );
}
