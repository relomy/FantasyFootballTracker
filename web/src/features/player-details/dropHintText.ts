// How a league's drop hint reads.
import { compact } from "@/lib/format";
import type { LeagueDropHint } from "./useDropHint";

const STILL = {
  yes: " Still ranked.",
  // Said by StaleStillRanked, which outlines it.
  stale: "",
  no: "",
  unchecked: " Couldn't check whether the experts still rank them.",
};

/** Starts lower case, to follow a league's name; null when there is nothing to say. */
export function dropHintText(hint: LeagueDropHint): string | null {
  if (hint.state === "none") return null;
  if (hint.state === "unchecked") return "couldn't check who to drop";
  const when = hint.week ? "this week" : "in 24h";
  const said = `could drop ${hint.player.fullName} (dropped ${compact(hint.count)} ${when})`;
  return hint.stillRanked === "no"
    ? said
    : `${said}.${STILL[hint.stillRanked]}`;
}
