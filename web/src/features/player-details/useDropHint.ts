import { useMyTeams } from "@/features/standing/useMyTeams";
import { dropHint, type DropHint } from "@/lib/dropHint";
import { useRosterTrending } from "@/queries/rosterTrending";
import type { ConfiguredLeague } from "@/types/dtos";
import {
  useExpertRanks,
  type ExpertRank,
  type ExpertRanks,
} from "./useExpertRanks";

export type LeagueDropHint =
  | Exclude<DropHint, { state: "candidate" }>
  | (Extract<DropHint, { state: "candidate" }> & {
      /**
       * Whether an Expert panel still ranks the player; "stale" when only stale ranks do,
       * "unchecked" when one couldn't be read.
       */
      stillRanked: "yes" | "stale" | "no" | "unchecked";
    });

const isFresh = (r: ExpertRank) => r.state === "ranked" && !r.stale;

// With no panel ranking them: whether that is known.
const unrankedAnswer = (states: Set<ExpertRank["state"]>) =>
  states.has("unchecked") ? "unchecked" : "no";

// Null while a panel could still turn out to rank the player, or to rank them freshly.
function stillRanked(ranks: ExpertRanks) {
  const all = Object.values(ranks);
  if (all.some(isFresh)) return "yes";
  const states = new Set(all.map((r) => r.state));
  if (states.has("pending")) return null;
  return states.has("ranked") ? "stale" : unrankedAnswer(states);
}

// The roster's side of the hint, before the experts are asked.
function useRosterHint(league: ConfiguredLeague): DropHint | null {
  const team = useMyTeams([league]).of(league);
  const { day, week } = useRosterTrending();
  if (team.state === "loading" || day.isPending || week.isPending) return null;
  if (team.state === "failed") return { state: "unchecked" };
  return team.state === "picked"
    ? dropHint(team.players, day.data, week.data)
    : { state: "none" };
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
