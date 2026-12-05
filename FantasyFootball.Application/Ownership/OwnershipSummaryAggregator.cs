namespace FantasyFootball.Application.Ownership;

public static class OwnershipSummaryAggregator
{
    public static IReadOnlyDictionary<string, OwnershipSummary> Summarize(
        LeagueRosterSnapshot snapshot,
        IReadOnlyCollection<string> playerIds,
        DateTimeOffset now
    )
    {
        var ids = playerIds.Distinct(StringComparer.Ordinal).ToArray();
        var map = new Dictionary<string, OwnershipSummary>(ids.Length, StringComparer.Ordinal);

        foreach (var id in ids)
        {
            var owned = 0;
            var checkedLeagues = 0;
            var unavailable = 0;
            var ownedIn = new List<OwnedLeagueRef>();
            var availableIn = new List<LeagueRef>();

            foreach (var league in snapshot.Leagues)
            {
                switch (league.AvailabilityOf(id))
                {
                    case LeagueAvailability.Owned owner:
                        owned++;
                        checkedLeagues++;
                        ownedIn.Add(
                            new OwnedLeagueRef(
                                league.Provider,
                                league.LeagueId,
                                league.LeagueName,
                                owner.Team.Team.Name
                            )
                        );
                        break;
                    case LeagueAvailability.Free:
                        checkedLeagues++;
                        availableIn.Add(
                            new LeagueRef(league.Provider, league.LeagueId, league.LeagueName)
                        );
                        break;
                    case LeagueAvailability.Unknown:
                        // Either reason leaves the denominator (GLOSSARY "Availability").
                        unavailable++;
                        break;
                    default:
                        // A new verdict must be counted on purpose, never skipped silently.
                        throw new System.Diagnostics.UnreachableException();
                }
            }

            map[id] = OwnershipSummary.From(
                owned,
                checkedLeagues,
                unavailable,
                ownedIn,
                availableIn,
                checkedLeagues > 0 ? now : null
            );
        }

        return map;
    }
}
