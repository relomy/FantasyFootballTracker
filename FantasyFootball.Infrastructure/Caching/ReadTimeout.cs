namespace FantasyFootball.Infrastructure.Caching;

/// <summary>
/// The timeout carve-out of docs/adr/0004. <see cref="HttpClient"/> reports a timeout as a
/// cancellation nobody asked for, so a read it ends is a failure (<see cref="TimeoutException"/>),
/// which callers that treat a failed read as unknown can catch while letting the caller's own
/// cancellation through.
/// </summary>
internal static class ReadTimeout
{
    /// <summary>Runs <paramref name="read"/>; a cancellation <paramref name="ct"/> did not ask for becomes a timeout.</summary>
    public static async Task<T> AsFailureAsync<T>(
        Func<Task<T>> read,
        string what,
        CancellationToken ct
    )
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Reading {what} timed out.", ex);
        }
    }

    /// <summary>For <see cref="TtlCache{TValue}"/>: a failure is remembered unless the caller cancelled.</summary>
    public static Func<Exception, bool> Remember(CancellationToken ct) =>
        _ => !ct.IsCancellationRequested;
}
