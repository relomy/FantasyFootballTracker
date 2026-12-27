// Per-league state of one player: the server's League availability verdict, with "mine"
// picked by the Viewing-as team. The verdict is never re-derived here.
import { leagueKey } from "@/lib/leagueMeta";
import type {
  AvailableLeagueRef,
  LeagueAvailability,
  OwnedLeagueRef,
  PlayerOwnership,
  PlayerOwnershipEntry,
  RosterSlot,
  UnknownReason,
} from "@/types/dtos";

export type LeagueState = {
  provider: string;
  leagueId: string;
  state:
    "freeAgent" | "waivers" | "owned" | "mine" | "unknown" | "noRosterSlot";
  team?: string;
  owner?: string;
  /** Where the player sits on the owning team; only set when owned. */
  slot?: RosterSlot;
  /** When a waivers player clears (UTC), if the server knows. */
  clearsAt?: string;
  /** Why an unknown league is unknown, when the server said. */
  reason?: UnknownReason;
};

type Ref = { provider: string; leagueId: string };

/** The Viewing-as team id per league key; null or absent when no team applies. */
export type ViewingAsTeams = ReadonlyMap<string, string | null>;

/** Whether `teamId` is the league's Viewing-as team; no team is ever guessed (#46). */
function isViewingAsTeam(
  ref: Ref,
  teamId: string | null | undefined,
  viewingAs: ViewingAsTeams,
): boolean {
  const team = viewingAs.get(leagueKey(ref.provider, ref.leagueId));
  return team != null && teamId === team;
}

/**
 * Mine = the server's verdict is owned and the owning team is the league's Viewing-as team.
 * The entry's own ownedByMe never decides it; no team is ever guessed (#46).
 */
export function ownedByViewingAsTeam(
  entry: PlayerOwnershipEntry,
  viewingAs: ViewingAsTeams,
): boolean {
  return (
    entry.leagueAvailability.state === "owned" &&
    isViewingAsTeam(entry, entry.teamId, viewingAs)
  );
}

/** Mine on a trending summary's Owned in entry: the same rule, from the entry's team id. */
export const ownedRefIsMine = (
  ref: OwnedLeagueRef,
  viewingAs: ViewingAsTeams,
): boolean => isViewingAsTeam(ref, ref.teamId, viewingAs);

type StateKey = LeagueState["state"];
type Verdict = Exclude<LeagueAvailability["state"], "owned">;

/** How one league state reads, and what it counts toward. The one place these live. */
export type StateLook = {
  /** The player can be got there: a free agent or on waivers. */
  available: boolean;
  /** The league can use the player, so it joins "Available in X of Y"; No roster slot cannot. */
  counted: boolean;
  /** Fixed text, the waiver tag with its clear time, or the owning team's name. */
  shows: "text" | "waivers" | "team";
  /** Compact chip text; for a team, the text when the team has no name. */
  chip: string;
  /** League row text; for a team, the text when the team has no name. */
  row: string;
  /** Background and text colours, shared by the chip and the row's pill. */
  tone: string;
  /** The league row shows a pill (a link when available) rather than plain text. */
  pill: boolean;
  /** The server verdict that maps straight to this state; owned and mine need the team. */
  verdict?: Verdict;
  /** Row text naming each Unknown reason, in place of the bare row text. */
  reasons?: Record<UnknownReason, string>;
};

const MUTED = "bg-muted text-muted-foreground";
const UNCHECKED = "border border-dashed border-unchecked text-muted-foreground";

export const LEAGUE_STATE: Record<StateKey, StateLook> = {
  freeAgent: {
    available: true,
    counted: true,
    shows: "text",
    chip: "Free agent",
    row: "Free agent",
    tone: "bg-add-now-cell text-add-now-cell-foreground",
    pill: true,
    verdict: "freeAgent",
  },
  waivers: {
    available: true,
    counted: true,
    shows: "waivers",
    chip: "On waivers",
    row: "On waivers",
    tone: "bg-wait-cell text-wait-cell-foreground",
    pill: true,
    verdict: "onWaivers",
  },
  mine: {
    available: false,
    counted: true,
    shows: "text",
    chip: "You",
    row: "On your roster",
    tone: "bg-yours-cell text-yours-cell-foreground font-semibold",
    pill: true,
  },
  owned: {
    available: false,
    counted: true,
    shows: "team",
    chip: "Rostered",
    row: "Rostered",
    tone: "bg-muted text-foreground",
    pill: false,
  },
  unknown: {
    available: false,
    counted: true,
    shows: "text",
    chip: "?",
    row: "Unknown",
    tone: UNCHECKED,
    pill: false,
    verdict: "unknown",
    reasons: {
      waiverStatusUnavailable: "Unknown · waiver status",
      unavailableLeague: "Unknown · league unavailable",
      incompleteRoster: "Unknown · incomplete roster",
      unmatchedPlayer: "Unknown · not matched",
    },
  },
  noRosterSlot: {
    available: false,
    counted: false,
    shows: "text",
    chip: "No slot",
    row: "No roster slot",
    tone: MUTED,
    pill: false,
    verdict: "noRosterSlot",
  },
};

const isStateKey = (k: string): k is StateKey => k in LEAGUE_STATE;
const STATE_KEYS: StateKey[] = Object.keys(LEAGUE_STATE).filter(isStateKey);

/** The state a server verdict (or an Available in entry's state) maps to. */
const fromVerdict = (
  base: Ref,
  v: { state: Verdict; waiverClearsAt?: string; reason?: UnknownReason },
): LeagueState => ({
  ...base,
  state:
    STATE_KEYS.find((k) => LEAGUE_STATE[k].verdict === v.state) ?? "unknown",
  clearsAt: v.waiverClearsAt,
  reason: v.reason,
});

/** The state of a verdict that names no team; a league that sent none is "unknown". */
export function verdictState(
  ref: Ref,
  verdict: LeagueAvailability | undefined,
): LeagueState {
  const base = { provider: ref.provider, leagueId: ref.leagueId };
  if (!verdict) return { ...base, state: "unknown" };
  if (verdict.state === "owned") return { ...base, state: "owned" };
  return fromVerdict(base, verdict);
}

/** A state's fixed chip and row text; the row names an Unknown reason where the table has one. */
export function textOf(s: LeagueState): { chip: string; row: string } {
  const look = LEAGUE_STATE[s.state];
  const named = s.reason ? look.reasons?.[s.reason] : undefined;
  return { chip: look.chip, row: named ?? look.row };
}

export const isAvailable = (state: StateKey): boolean =>
  LEAGUE_STATE[state].available;

function stateOf(
  ref: Ref,
  entry: PlayerOwnershipEntry | undefined,
  viewingAs: ViewingAsTeams,
): LeagueState {
  const base = { provider: ref.provider, leagueId: ref.leagueId };
  // No verdict for a configured league is undeterminable, never "not owned" (docs/adr/0004).
  if (!entry) return { ...base, state: "unknown" };
  const verdict = entry.leagueAvailability;
  if (verdict.state === "owned") return ownedState(base, entry, viewingAs);
  return fromVerdict(base, verdict);
}

function ownedState(
  base: Ref,
  entry: PlayerOwnershipEntry,
  viewingAs: ViewingAsTeams,
): LeagueState {
  return {
    ...base,
    state: ownedByViewingAsTeam(entry, viewingAs) ? "mine" : "owned",
    team: entry.teamName ?? undefined,
    owner: entry.ownerName ?? undefined,
    slot: entry.slot,
  };
}

/** The state of a trending summary's Available in entry. */
export const availableState = (a: AvailableLeagueRef): LeagueState =>
  fromVerdict({ provider: a.provider, leagueId: a.leagueId }, a);

/** The player's state in one league; "unknown" until ownership loads. */
export function leagueState(
  ref: Ref,
  ownership: PlayerOwnership | undefined,
  viewingAs: ViewingAsTeams,
): LeagueState {
  if (!ownership) return { ...ref, state: "unknown" };
  const entry = ownership.ownerships.find(
    (e) => e.provider === ref.provider && e.leagueId === ref.leagueId,
  );
  return stateOf(ref, entry, viewingAs);
}

/** One state per requested league; every league is "unknown" until ownership loads. */
export function leagueStates(
  refs: Ref[],
  ownership: PlayerOwnership | undefined,
  viewingAs: ViewingAsTeams,
): LeagueState[] {
  return refs.map((ref) => leagueState(ref, ownership, viewingAs));
}

/** Leagues where the player can be got: a free agent or on waivers. */
export const availableCount = (states: LeagueState[]): number =>
  states.filter((s) => isAvailable(s.state)).length;

/** Leagues that can use the player: the "of Y" in "Available in X of Y". */
export const countedCount = (states: LeagueState[]): number =>
  states.filter((s) => LEAGUE_STATE[s.state].counted).length;
