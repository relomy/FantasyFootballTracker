import type { InjuryReason } from "@/types/dtos";

/** How each reason an injury status is unknown reads. The one place these live. */
export const INJURY_REASON_LABEL: Record<InjuryReason, string> = {
  readFailed: "Injury catalog couldn't be read",
};
