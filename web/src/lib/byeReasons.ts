import type { ByeReason } from "@/types/dtos";

/** How each reason a bye week is unknown reads. The one place these live. */
export const BYE_REASON_LABEL: Record<ByeReason, string> = {
  readFailed: "Schedule couldn't be read",
  teamUnmatched: "Team not found in the schedule",
};
