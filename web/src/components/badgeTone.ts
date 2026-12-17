import type { InjurySeverity } from "@/lib/injury";

/** The tone of a compact status badge: attention (a warning) or serious (won't play). */
export type BadgeTone = "attention" | "serious" | "neutral";

/** The tint shared by the compact status badges, keyed by design-system tone. */
export const BADGE_TONE: Record<BadgeTone, string> = {
  attention: "bg-attention/15 text-attention",
  serious: "bg-serious/15 text-serious",
  neutral: "bg-muted text-muted-foreground",
};

/** The tone an injury severity is shown in: warn injuries are attention. */
export const SEVERITY_TONE: Record<InjurySeverity, BadgeTone> = {
  warn: "attention",
  serious: "serious",
};

/** The size and shape of a compact status badge; it never shrinks, so it stays in narrow rows. */
export const BADGE_BASE =
  "inline-flex shrink-0 items-center whitespace-nowrap rounded px-1 py-0.5 text-[11px] font-semibold leading-none";
