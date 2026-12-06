// Per-league state of one player: the server's League availability verdict, with "mine"
// picked by the Viewing-as team. The verdict is never re-derived here.
import { leagueKey } from "@/lib/leagueMeta";
import type {
  AvailableLeagueRef,
  PlayerOwnership,
  PlayerOwnershipEntry,
} from "@/types/dtos";

export type LeagueState = {
  provider: string;
  leagueId: string;
  state: "freeAgent" | "waivers" | "owned" | "mine" | "unknown" | "noSlot";
  team?: string;
  owner?: string;
  /** When a waivers player clears (UTC), if the server knows. */
  clearsAt?: string;
};

type Ref = { provider: string; leagueId: string };

/** The Viewing-as team id per league key; null or absent when no team applies. */
export type ViewingAsTeams = ReadonlyMap<string, string | null>;

/**
 * Mine = the server's verdict is owned and the owning team is the league's Viewing-as team.
 * The entry's own ownedByMe never decides it; no team is ever guessed (#46).
 */
export function ownedByViewingAsTeam(
  entry: PlayerOwnershipEntry,
  viewingAs: ViewingAsTeams,
): boolean {
  if (entry.leagueAvailability.state !== "owned") return false;
  const team = viewingAs.get(leagueKey(entry.provider, entry.leagueId));
  return team != null && entry.teamId === team;
}

// Verdicts that map one-to-one; owned and onWaivers carry more and are handled first.
const PLAIN: Record<
  "freeAgent" | "unknown" | "noRosterSlot",
  LeagueState["state"]
> = { freeAgent: "freeAgent", unknown: "unknown", noRosterSlot: "noSlot" };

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
  if (verdict.state === "onWaivers")
    return { ...base, state: "waivers", clearsAt: verdict.waiverClearsAt };
  return { ...base, state: PLAIN[verdict.state] };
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
  };
}

/** The state of a trending summary's Available in entry. */
export const availableState = (a: AvailableLeagueRef): LeagueState =>
  a.state === "onWaivers"
    ? { ...a, state: "waivers", clearsAt: a.waiverClearsAt }
    : { ...a, state: "freeAgent" };

/** One state per requested league; every league is "unknown" until ownership loads. */
export function leagueStates(
  refs: Ref[],
  ownership: PlayerOwnership | undefined,
  viewingAs: ViewingAsTeams,
): LeagueState[] {
  return refs.map((ref) => {
    if (!ownership) return { ...ref, state: "unknown" };
    const entry = ownership.ownerships.find(
      (e) => e.provider === ref.provider && e.leagueId === ref.leagueId,
    );
    return stateOf(ref, entry, viewingAs);
  });
}

/** Leagues where the player can be got: a free agent or on waivers. */
export const availableCount = (states: LeagueState[]): number =>
  states.filter((s) => s.state === "freeAgent" || s.state === "waivers").length;
