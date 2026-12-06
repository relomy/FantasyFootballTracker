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

    /// <summary>
    /// The ESPN player id the authoritative crosswalk gives a canonical player id, or null when it
    /// has none. Learned mappings are provisional, so they never answer here.
    /// </summary>
    string? MapInternalToEspn(string internalId);

    /// <summary>
    /// Persist a mapping from ESPN player id -> internal player id.
    /// Returns true if a new mapping was added (i.e., it didn’t already exist).
    /// </summary>
    bool TryLearnEspnToInternal(string espnPlayerId, string internalId);
}
