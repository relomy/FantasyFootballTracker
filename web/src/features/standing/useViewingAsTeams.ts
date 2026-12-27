import { viewingAsTeam } from "@/hooks/useViewingAs";
import { leagueKey } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";
import { useRostersFor } from "@/queries/roster";
import type { ConfiguredLeague } from "@/types/dtos";

/**
 * The Viewing-as team per league, chosen from each league's roster by the same rule as
 * My team and Market. A league whose roster has not loaded has no team.
 * `rosters[i]` belongs to `leagues[i]`: useQueries returns results in query order.
 */
export function useViewingAsTeams(leagues: ConfiguredLeague[]) {
  const rosters = useRostersFor(leagues);
  const teams: ViewingAsTeams = new Map(
    leagues.map((l, i) => [
      leagueKey(l.provider, l.leagueId),
      viewingAsTeam(l, rosters[i]?.data?.teams.map((t) => t.team) ?? []),
    ]),
  );
  return { teams, rosters };
}
