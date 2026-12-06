namespace FantasyFootball.Application.Ownership;

public static class OwnershipSummaryAggregator
{
    /// <summary>
    /// One Ownership summary per player in <paramref name="playerIds"/>, from a snapshot captured
    /// for those players.
    /// </summary>
    public static IReadOnlyDictionary<string, OwnershipSummary> Summarize(
        LeagueRosterSnapshot snapshot,
        IReadOnlyCollection<string> playerIds,
        DateTimeOffset now
    )
    {
        var ids = playerIds.Distinct(StringComparer.Ordinal).ToArray();
        var map = new Dictionary<string, OwnershipSummary>(ids.Length, StringComparer.Ordinal);

        foreach (var id in ids)
            map[id] = SummarizeOne(snapshot, id, now);

        return map;
    }

    private static OwnershipSummary SummarizeOne(
        LeagueRosterSnapshot snapshot,
        string playerId,
        DateTimeOffset now
    )
    {
        var unavailable = 0;
        var noRosterSlot = 0;
        var ownedIn = new List<OwnedLeagueRef>();
        var availableIn = new List<AvailableLeagueRef>();

        foreach (var league in snapshot.Leagues)
        {
            switch (league.AvailabilityOf(playerId))
            {
                case LeagueAvailability.Owned owner:
                    ownedIn.Add(
                        new OwnedLeagueRef(
                            league.Provider,
                            league.LeagueId,
                            league.LeagueName,
                            owner.Team.Team.Name,
                            owner.Team.Team.TeamId
                        )
                    );
                    break;
                case LeagueAvailability.FreeAgent:
                    availableIn.Add(
                        AvailableLeagueRef.FreeAgent(
                            league.Provider,
                            league.LeagueId,
                            league.LeagueName
                        )
                    );
                    break;
                case LeagueAvailability.OnWaivers waivers:
                    availableIn.Add(
                        AvailableLeagueRef.OnWaivers(
                            league.Provider,
                            league.LeagueId,
                            league.LeagueName,
                            waivers.ClearsAt
                        )
                    );
                    break;
                case LeagueAvailability.Unknown:
                    // Every reason leaves the denominator (GLOSSARY "Ownership headline").
                    unavailable++;
                    break;
                case LeagueAvailability.NoRosterSlot:
                    // The league cannot use the player: neither checked nor unavailable, but it
                    // answered, so the headline is Unowned rather than Unknown.
                    noRosterSlot++;
                    break;
                default:
                    // A new verdict must be counted on purpose, never skipped silently.
                    throw new System.Diagnostics.UnreachableException();
            }
        }

        var checkedLeagues = ownedIn.Count + availableIn.Count;
        return OwnershipSummary.From(
            ownedIn.Count,
            checkedLeagues,
            unavailable,
            ownedIn,
            availableIn,
            checkedLeagues + noRosterSlot > 0 ? now : null,
            noRosterSlot
        );
    }
}
