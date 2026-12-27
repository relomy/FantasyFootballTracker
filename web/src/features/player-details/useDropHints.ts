import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import { dropHint, type DropHint } from "@/lib/dropHint";
import { leagueKey } from "@/lib/leagueMeta";
import { useTrendingPlayers } from "@/queries/trending";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { ConfiguredLeague } from "@/types/dtos";
import { expertRank } from "./expertRank";

export type LeagueDropHint =
  | Exclude<DropHint, { state: "candidate" }>
  | (Extract<DropHint, { state: "candidate" }> & {
      /** Whether an Expert panel still ranks the player; "unchecked" when one couldn't be read. */
      stillRanked: "yes" | "no" | "unchecked";
    });

/**
 * Each league's drop hint, by league key; null while its reads are pending. A league with no
 * Viewing-as team has none.
 */
export function useDropHints(leagues: ConfiguredLeague[]) {
  const { teams, rosters } = useViewingAsTeams(leagues);
  const day = useTrendingPlayers(24);
  const week = useTrendingPlayers(168);
  const footballers = useWaiverRanks("fantasyFootballers");
  const pros = useWaiverRanks("fantasyPros");

  function stillRanked(player: { playerId: string; position: string }) {
    const ranks = new Set(
      [
        expertRank("fantasyFootballers", footballers, player),
        expertRank("fantasyPros", pros, player),
      ].map((r) => r.state),
    );
    if (ranks.has("ranked")) return "yes";
    if (ranks.has("pending")) return null;
    return ranks.has("unchecked") ? "unchecked" : "no";
  }

  return (key: string): LeagueDropHint | null => {
    const i = leagues.findIndex(
      (l) => leagueKey(l.provider, l.leagueId) === key,
    );
    const roster = rosters[i];
    if (!roster || roster.isPending || day.isPending || week.isPending)
      return null;
    if (!roster.data) return { state: "unchecked" };
    const team = roster.data.teams.find(
      (t) => t.team.teamId === teams.get(key),
    );
    if (!team) return { state: "none" };
    const hint = dropHint(team.players, day.data, week.data);
    if (hint.state !== "candidate") return hint;
    const ranked = stillRanked(hint.player);
    return ranked && { ...hint, stillRanked: ranked };
  };
}
