import { useViewingAsTeams } from "@/features/standing/useViewingAsTeams";
import { dropHint, type DropHint } from "@/lib/dropHint";
import { leagueKey } from "@/lib/leagueMeta";
import { useRosterTrending } from "@/queries/rosterTrending";
import type { ConfiguredLeague } from "@/types/dtos";
import { useExpertRanks, type ExpertRanks } from "./useExpertRanks";

export type LeagueDropHint =
  | Exclude<DropHint, { state: "candidate" }>
  | (Extract<DropHint, { state: "candidate" }> & {
      /** Whether an Expert panel still ranks the player; "unchecked" when one couldn't be read. */
      stillRanked: "yes" | "no" | "unchecked";
    });

// Null while a panel could still turn out to rank the player.
function stillRanked(ranks: ExpertRanks) {
  const states = new Set(Object.values(ranks).map((r) => r.state));
  if (states.has("ranked")) return "yes";
  if (states.has("pending")) return null;
  return states.has("unchecked") ? "unchecked" : "no";
}

// The roster's side of the hint, before the experts are asked.
function useRosterHint(league: ConfiguredLeague): DropHint | null {
  const { teams, rosters } = useViewingAsTeams([league]);
  const { day, week } = useRosterTrending();
  const [roster] = rosters;
  if (!roster || roster.isPending || day.isPending || week.isPending)
    return null;
  if (!roster.data) return { state: "unchecked" };
  const id = teams.get(leagueKey(league.provider, league.leagueId));
  const team = roster.data.teams.find((t) => t.team.teamId === id);
  return team ? dropHint(team.players, day.data, week.data) : { state: "none" };
}

/**
 * The league's drop hint; null while its reads are pending. A league with no Viewing-as team has
 * none.
 */
export function useDropHint(league: ConfiguredLeague): LeagueDropHint | null {
  const hint = useRosterHint(league);
  const ranks = useExpertRanks(
    hint?.state === "candidate" ? hint.player : undefined,
  );
  if (hint?.state !== "candidate") return hint;
  const ranked = stillRanked(ranks);
  return ranked && { ...hint, stillRanked: ranked };
}
