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

export type CellState = LeagueState["state"];

/** With every league in view, a cell takes the first of these that any league has. */
const PRIORITY: CellState[] = [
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
};

/** What "yours" is read from: each league's Viewing-as team and its roster. */
export type MyTeams = {
  viewingAs: ViewingAsTeams;
  rosters: ReadonlyMap<string, Roster | undefined>;
};

// Waiver ranks verdicts name no owning team, so "mine" is read from the Viewing-as team's roster.
function isOnMyTeam(key: string, playerId: string, mine: MyTeams): boolean {
  const teamId = mine.viewingAs.get(key);
  return !!mine.rosters
    .get(key)
    ?.teams.find((t) => t.team.teamId === teamId)
    ?.players.some((p) => p.playerId === playerId);
}

function stateIn(
  entry: WaiverRankEntry,
  { league, key }: LabelledLeague,
  mine: MyTeams,
): LeagueState {
  const sent = entry.leagues.find(
    (l) => leagueKey(l.provider, l.leagueId) === key,
  );
  const state = verdictState(league, sent?.leagueAvailability);
  return state.state === "owned" &&
    entry.player &&
    isOnMyTeam(key, entry.player.playerId, mine)
    ? { ...state, state: "mine" }
    : state;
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
  const short = waiverLabel(soonest).short.replace("W · ", "");
  return { short, said: `on waivers until ${short}` };
}

const joined = (parts: (string | undefined)[], by: string) =>
  parts.filter(Boolean).join(by);

// The first of PRIORITY that any league in view has.
const bestState = (states: LeagueState[]): CellState =>
  PRIORITY.find((p) => states.some((s) => s.state === p)) ?? "unknown";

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
  const states = leagues.map((l) => stateIn(entry, l, mine));
  const state = bestState(states);
  const day = state === "waivers" ? waiverDay(states) : undefined;
  const { line, said } = lines(entry, state, day);
  return {
    state,
    name: shortName(fullName, position),
    line,
    said: `${fullName}, ${said}`,
  };
}
