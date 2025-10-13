namespace FantasyFootball.Application.Abstractions;

public interface IPlayerIdCrosswalk
{
    /// <summary>
    /// Map an ESPN player id to the app's canonical player id (from Sleeper snapshot).
    /// Returns null when no mapping is known.
    /// </summary>
    string? MapEspnToInternal(string espnPlayerId);

    /// <summary>
    /// Bulk map, skipping null/empty inputs and unknown ids.
    /// </summary>
    IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds);
}
