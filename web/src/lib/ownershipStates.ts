// Per-league state of one player: the server's League availability verdict, with "mine"
// picked by the Viewing-as team. The verdict is never re-derived here.
import { leagueKey } from "@/lib/leagueMeta";
import type { PlayerOwnership, PlayerOwnershipEntry } from "@/types/dtos";

export type LeagueState = {
  provider: string;
  leagueId: string;
  state: "free" | "owned" | "mine" | "unknown";
  team?: string;
  owner?: string;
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

function stateOf(
  ref: Ref,
  entry: PlayerOwnershipEntry | undefined,
  viewingAs: ViewingAsTeams,
): LeagueState {
  const base = { provider: ref.provider, leagueId: ref.leagueId };
  // No verdict for a configured league is undeterminable, never "not owned" (docs/adr/0004).
  if (!entry) return { ...base, state: "unknown" };
  const { state } = entry.leagueAvailability;
  if (state !== "owned") return { ...base, state };
  return {
    ...base,
    state: ownedByViewingAsTeam(entry, viewingAs) ? "mine" : "owned",
    team: entry.teamName ?? undefined,
    owner: entry.ownerName ?? undefined,
  };
}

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

export const freeCount = (states: LeagueState[]): number =>
  states.filter((s) => s.state === "free").length;
