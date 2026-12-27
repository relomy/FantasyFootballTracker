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

/** The server verdicts that map straight to a state; owned and mine need the team. */
const FROM_VERDICT: Record<Verdict, StateKey> = {
  freeAgent: "freeAgent",
  onWaivers: "waivers",
  unknown: "unknown",
  noRosterSlot: "noRosterSlot",
};

/** The state a server verdict (or an Available in entry's state) maps to. */
const fromVerdict = (
  base: Ref,
  v: { state: Verdict; waiverClearsAt?: string; reason?: UnknownReason },
): LeagueState => ({
  ...base,
  state: FROM_VERDICT[v.state],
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

/** The player can be got there: a free agent or on waivers. */
export const isAvailable = (state: StateKey): boolean =>
  state === "freeAgent" || state === "waivers";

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
