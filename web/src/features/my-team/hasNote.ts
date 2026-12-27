// Whether InjuryNote and ByeNote write anything, for a line that spaces its own parts.
import { rosterInjury } from "@/lib/injury";
import type { RosterPlayer } from "@/types/dtos";

export const hasInjuryNote = (status: RosterPlayer["injuryStatus"]) =>
  (typeof status === "object" && status?.state === "unknown") ||
  !!rosterInjury(status);

export const hasByeNote = (bye: RosterPlayer["byeThisWeek"]) =>
  bye?.state === "unknown" || !!bye?.value;
