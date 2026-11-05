// Per-league state of one player, derived from the ownership endpoint.
import type { PlayerOwnership, PlayerOwnershipEntry, Team } from "@/types/dtos";

export type LeagueState = {
  provider: string;
  leagueId: string;
  state: "free" | "owned" | "mine" | "unknown";
  team?: string;
  owner?: string;
};

/** Whether an ownership/team record says it is mine; false and absent are neutral. */
export const isMine = (e: { ownedByMe?: boolean }): boolean =>
  e.ownedByMe === true;

/** Ids of the teams flagged as mine (several are possible; callers must not guess). */
export const mineTeamIds = (teams: Team[]): string[] =>
  teams.filter(isMine).map((t) => t.teamId);

type Ref = { provider: string; leagueId: string };

function stateOf(
  ref: Ref,
  entry: PlayerOwnershipEntry | undefined,
): LeagueState {
  const base = { provider: ref.provider, leagueId: ref.leagueId };
  if (!entry) return { ...base, state: "free" };
  if (!entry.teamId) {
    // A "not owned" result from an incompletely mapped league cannot be trusted.
    return { ...base, state: entry.dataIncomplete ? "unknown" : "free" };
  }
  return {
    ...base,
    // ownedByMe=false is neutral: the player is owned, not "not mine".
    state: isMine(entry) ? "mine" : "owned",
    team: entry.teamName ?? undefined,
    owner: entry.ownerName ?? undefined,
  };
}

/** One state per requested league; every league is "unknown" until ownership loads. */
export function leagueStates(
  refs: Ref[],
  ownership: PlayerOwnership | undefined,
): LeagueState[] {
  return refs.map((ref) => {
    if (!ownership) return { ...ref, state: "unknown" };
    const entry = ownership.ownerships.find(
      (e) => e.provider === ref.provider && e.leagueId === ref.leagueId,
    );
    return stateOf(ref, entry);
  });
}

export const freeCount = (states: LeagueState[]): number =>
  states.filter((s) => s.state === "free").length;
