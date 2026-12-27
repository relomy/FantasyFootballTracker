import { leagueKey } from "@/lib/leagueMeta";
import { leagueState, type LeagueState } from "@/lib/ownershipStates";
import { useOwnershipFor } from "@/queries/playerSearch";
import type { ConfiguredLeague } from "@/types/dtos";
import { useViewingAsTeams } from "./useViewingAsTeams";

/**
 * Where each listed player stands per league; null while still being checked. An owned player
 * waits for that league's roster too, so it never reads "Taken" and then turns out to be yours.
 * `i` is the player's position in `ids`.
 */
export function useLeagueColumns(leagues: ConfiguredLeague[], ids: string[]) {
  const owns = useOwnershipFor(ids);
  const { teams, rosters } = useViewingAsTeams(leagues);
  const rosterPending = new Set(
    leagues
      .filter((_, i) => rosters[i]?.isPending)
      .map((l) => leagueKey(l.provider, l.leagueId)),
  );
  return (i: number, league: ConfiguredLeague): LeagueState | null => {
    const own = owns[i];
    if (!own || own.isPending) return null;
    const state = leagueState(league, own.data, teams);
    const owned = state.state === "owned" || state.state === "mine";
    return owned &&
      rosterPending.has(leagueKey(league.provider, league.leagueId))
      ? null
      : state;
  };
}
