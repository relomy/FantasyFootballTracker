// What one grid cell says about one ranked player: the state that colours it and its two lines.
import { injuryOf } from "@/lib/injury";
import { leagueKey, type LabelledLeague } from "@/lib/leagueMeta";
import {
  verdictState,
  type LeagueState,
  type ViewingAsTeams,
} from "@/lib/ownershipStates";
import { waiverLabel } from "@/lib/waivers";
import type { Roster, WaiverRankEntry } from "@/types/dtos";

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

/** What "yours" is read from: each league's Viewing-as team and its roster. */
export type MyTeams = {
  viewingAs: ViewingAsTeams;
  rosters: ReadonlyMap<string, Roster | undefined>;
  /** Leagues whose roster is still being read, and those whose read failed. */
  pending: ReadonlySet<string>;
  failed: ReadonlySet<string>;
};

// Waiver ranks verdicts name no owning team, so "mine" is read from the Viewing-as team's roster.
function isOnMyTeam(key: string, playerId: string, mine: MyTeams): boolean {
  const teamId = mine.viewingAs.get(key);
  return !!mine.rosters
    .get(key)
    ?.teams.find((t) => t.team.teamId === teamId)
    ?.players.some((p) => p.playerId === playerId);
}

/**
 * The player's state in one league. Null while a taken player's roster is still being read, so
 * nothing reads "Taken" and then turns out to be yours.
 */
export function standingIn(
  entry: WaiverRankEntry,
  { league, key }: LabelledLeague,
  mine: MyTeams,
): { state: LeagueState | null; mineUnchecked: boolean } {
  const sent = entry.leagues.find(
    (l) => leagueKey(l.provider, l.leagueId) === key,
  );
  const state = verdictState(league, sent?.leagueAvailability);
  if (state.state !== "owned" || !entry.player)
    return { state, mineUnchecked: false };
  if (mine.pending.has(key)) return { state: null, mineUnchecked: false };
  return isOnMyTeam(key, entry.player.playerId, mine)
    ? { state: { ...state, state: "mine" }, mineUnchecked: false }
    : { state, mineUnchecked: mine.failed.has(key) };
}

const SUFFIXES = /^(jr\.?|sr\.?|i{2,3}|iv|v)$/i;

/** The last name; a defense goes by its nickname. */
function shortName(fullName: string, position: string): string {
  const words = fullName.split(" ").filter((w) => !SUFFIXES.test(w));
  if (position === "DST" || position === "DEF") return words.at(-1) ?? fullName;
  return words.slice(1).join(" ") || fullName;
}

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
  mine: MyTeams,
) {
  const { fullName, position } = entry.player ?? entry.unmatched;
  const states = leagues.map((l) => standingIn(entry, l, mine).state);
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
