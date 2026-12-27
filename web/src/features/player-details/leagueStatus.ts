// How a league's state reads in a player's details.
import type { LeagueState } from "@/lib/ownershipStates";
import { waiverLabel } from "@/lib/waivers";
import type { UnknownReason } from "@/types/dtos";

const REASONS: Record<UnknownReason, string> = {
  waiverStatusUnavailable: "waiver status",
  unavailableLeague: "league unavailable",
  incompleteRoster: "incomplete roster",
  unmatchedPlayer: "not matched",
};

const onWaivers = (clearsAt: string | undefined) => {
  const day = waiverLabel(clearsAt).day;
  return day ? `On waivers until ${day}` : "On waivers, day unknown";
};

const WORDS: Record<LeagueState["state"], (s: LeagueState) => string> = {
  freeAgent: () => "Free agent, add now",
  waivers: (s) => onWaivers(s.clearsAt),
  mine: () => "Yours",
  owned: () => "Taken",
  noRosterSlot: () => "No slot",
  unknown: (s) =>
    s.reason ? `Couldn't check: ${REASONS[s.reason]}` : "Couldn't check",
};

/**
 * `state` is null while it is being checked. `mineUnchecked`: the roster that says whether a
 * taken player is yours could not be read.
 */
export function leagueStatus(
  state: LeagueState | null,
  mineUnchecked?: boolean,
): string {
  if (!state) return "Checking…";
  if (mineUnchecked && state.state === "owned")
    return "Taken, couldn't check if yours";
  return WORDS[state.state](state);
}
