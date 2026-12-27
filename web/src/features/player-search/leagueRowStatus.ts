// How a league's state reads on the player page: fuller than a details card, since the row has
// the league's whole name and room for the lineup spot.
import { leagueStatus } from "@/features/player-details/leagueStatus";
import type { Standing } from "@/features/standing/useStandings";
import type { LeagueState } from "@/lib/ownershipStates";
import { providerName } from "@/lib/providerName";
import type { RosterSlot } from "@/types/dtos";

const SPOT: Record<RosterSlot, string> = {
  starter: ", starting",
  bench: ", on the bench",
  reserve: ", in an IR spot",
  unknown: "",
};

const PLURAL: Record<string, string> = {
  QB: "quarterbacks",
  RB: "running backs",
  WR: "wide receivers",
  TE: "tight ends",
  K: "kickers",
  DEF: "defenses",
};

const TONE: Record<LeagueState["state"], string> = {
  freeAgent: "font-semibold text-add-now",
  waivers: "font-semibold text-wait",
  mine: "font-semibold text-yours",
  owned: "text-muted-foreground",
  noRosterSlot: "text-muted-foreground",
  unknown:
    "mt-1 inline-block rounded-md border border-dashed border-unchecked px-2 py-px text-foreground",
};

function words(
  s: LeagueState,
  mineUnchecked: boolean,
  position: string,
): string {
  const spot = SPOT[s.slot ?? "unknown"];
  if (s.state === "mine") return `On your team${spot}`;
  if (s.state === "noRosterSlot")
    return `No slot for ${PLURAL[position] ?? "this position"}`;
  if (s.state === "owned") {
    const taken = `${s.team ?? "Taken"}${spot}`;
    return mineUnchecked ? `${taken}. Couldn't check if yours` : taken;
  }
  if (s.reason === "unavailableLeague")
    return `Couldn't check: ${providerName(s.provider)} didn't answer`;
  return leagueStatus(s);
}

export function leagueRowStatus(
  { state, mineUnchecked }: Standing & { state: LeagueState },
  position: string,
) {
  return {
    text: words(state, mineUnchecked, position),
    tone: TONE[state.state],
  };
}
