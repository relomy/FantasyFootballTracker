// Display text for an On waivers league: the day it clears and the full local clear time.

const WEEK_MS = 7 * 24 * 60 * 60 * 1000;

export type WaiverLabel = {
  /** The full local clear time, for the title and screen readers. */
  full: string;
  /** "Mon" within 7 days, "Dec 14" later, for a narrow cell; absent when the clear time is unknown. */
  day?: string;
};

export function waiverLabel(
  clearsAt: string | undefined,
  now: Date = new Date(),
): WaiverLabel {
  if (!clearsAt) return { full: "On waivers, clear time unknown" };
  const at = new Date(clearsAt);
  const ahead = at.getTime() - now.getTime();
  const day =
    ahead >= 0 && ahead < WEEK_MS
      ? at.toLocaleDateString("en-US", { weekday: "short" })
      : at.toLocaleDateString("en-US", { month: "short", day: "numeric" });
  const full = at.toLocaleString("en-US", {
    weekday: "short",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    hourCycle: "h23",
    minute: "2-digit",
  });
  return { full: `On waivers until ${full}`, day };
}
