// What one grid cell says about one ranked player: the state that colours it and its two lines.
import type { StandingOf } from "@/features/standing/useStandings";
import { injuryOf } from "@/lib/injury";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { LeagueState } from "@/lib/ownershipStates";
import { shortName } from "@/lib/shortName";
import { waiverLabel } from "@/lib/waivers";
import type { WaiverRankEntry } from "@/types/dtos";

/** "pending": a taken player who may yet turn out to be yours. */
export type CellState = LeagueState["state"] | "pending";

/** With every league in view, a cell takes the first of these that any league has. */
const PRIORITY: LeagueState["state"][] = [
  "freeAgent",
  "waivers",
  "mine",
  "unknown",
  "owned",
  "noRosterSlot",
];

const WORDS: Record<CellState, string> = {
  freeAgent: "add now",
  waivers: "on waivers",
  mine: "yours",
  unknown: "couldn't check",
  owned: "taken",
  noRosterSlot: "no roster slot",
  pending: "checking",
};

// The soonest of the given leagues' waiver runs; "W" when none says when it clears.
function waiverDay(states: LeagueState[]): { short: string; said: string } {
  const [soonest] = states
    .flatMap((s) => (s.state === "waivers" && s.clearsAt ? [s.clearsAt] : []))
    .toSorted();
  if (!soonest) return { short: "W", said: "on waivers, day unknown" };
  const short = waiverLabel(soonest).day ?? "W";
  return { short, said: `on waivers until ${short}` };
}

const joined = (parts: (string | undefined)[], by: string) =>
  parts.filter(Boolean).join(by);

// The first of PRIORITY that any league in view has. A league still being checked could only
// make the cell "yours", so it holds back anything below that.
function bestState(states: (LeagueState | null)[]): CellState {
  const best = PRIORITY.find((p) => states.some((s) => s?.state === p));
  const settled = best === "freeAgent" || best === "waivers" || best === "mine";
  return !settled && states.includes(null) ? "pending" : (best ?? "unknown");
}

type Day = ReturnType<typeof waiverDay> | undefined;
type Injury = ReturnType<typeof injuryOf>;

// An Unmatched player is also "couldn't check", so both lines say which it is.
function lines(entry: WaiverRankEntry, state: CellState, day: Day) {
  const injury: Injury = injuryOf(entry.player?.injuryStatus);
  const rank = entry.waiverRank.replace(/^\D+/, "");
  const said = [entry.waiverRank, injury?.label, day?.said ?? WORDS[state]];
  const line = [rank, injury?.code, day?.short];
  if (entry.unmatched) {
    line.push("no match");
    said.push("not matched");
  }
  return { line: joined(line, " · "), said: joined(said, ", ") };
}

/** `leagues` are those in view: every configured one, or the chosen one. */
export function cellOf(
  entry: WaiverRankEntry,
  leagues: LabelledLeague[],
  standingOf: StandingOf<WaiverRankEntry>,
) {
  const { fullName, position } = entry.player ?? entry.unmatched;
  const states = leagues.map((l): LeagueState | null => {
    const { state, mineUnchecked } = standingOf(entry, l.league);
    // Taken, but possibly by you: that is not yet known.
    return mineUnchecked && state?.state === "owned"
      ? { ...state, state: "unknown" }
      : state;
  });
  const state = bestState(states);
  const known = states.filter((s) => s !== null);
  const day = state === "waivers" ? waiverDay(known) : undefined;
  const { line, said } = lines(entry, state, day);
  return {
    state,
    name: shortName(fullName, position),
    line,
    said: `${fullName}, ${said}`,
  };
}
