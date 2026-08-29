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
                if (!league.DataAvailable)
                {
                    unavailable++;
                }
                else if (league.Owners.TryGetValue(id, out var team))
                {
                    owned++;
                    checkedLeagues++;
                    ownedIn.Add(
                        new OwnedLeagueRef(
                            league.Provider,
                            league.LeagueId,
                            league.LeagueName,
                            team.Team.Name
                        )
                    );
                }
                else if (league.DataComplete)
                {
                    checkedLeagues++;
                    availableIn.Add(
                        new LeagueRef(league.Provider, league.LeagueId, league.LeagueName)
                    );
                }
                else
                {
                    unavailable++;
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
