import type { InjurySeverity } from "@/lib/injury";

/** The tone of a compact status badge, named for its meaning. */
export type BadgeTone = "wait" | "cantPlay" | "unchecked";

/** The tint shared by the compact status badges, keyed by design-system tone. */
export const BADGE_TONE: Record<BadgeTone, string> = {
  wait: "bg-wait-cell text-wait-cell-foreground",
  cantPlay: "bg-cant-play/10 text-cant-play",
  unchecked: "border border-dashed border-unchecked text-muted-foreground",
};

/** The tone an injury severity is shown in: warn injuries share the waiting colour. */
export const SEVERITY_TONE: Record<InjurySeverity, BadgeTone> = {
  warn: "wait",
  serious: "cantPlay",
};

/** The size and shape of a compact status badge; it never shrinks, so it stays in narrow rows. */
export const BADGE_BASE =
  "inline-flex shrink-0 items-center whitespace-nowrap rounded px-1 py-0.5 text-[11px] font-semibold leading-none";
