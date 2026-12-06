import type { InjurySeverity } from "@/lib/injury";

/** The tint shared by the compact status badges: warn (may still play) and serious (won't). */
export const BADGE_TONE: Record<InjurySeverity, string> = {
  warn: "bg-attention/15 text-attention",
  serious: "bg-serious/15 text-serious",
};

/** The size and shape of a compact status badge; it never shrinks, so it stays in narrow rows. */
export const BADGE_BASE =
  "inline-flex shrink-0 items-center whitespace-nowrap rounded px-1 py-0.5 text-[11px] font-semibold leading-none";
