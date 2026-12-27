// Display text for an On waivers league: a short "W · Mon" tag and the full local clear time.

const WEEK_MS = 7 * 24 * 60 * 60 * 1000;

export type WaiverLabel = {
  /** "W · Mon" within 7 days, "W · Dec 14" later, "W" when the clear time is unknown. */
  short: string;
  /** The full local clear time, for the title and screen readers. */
  full: string;
  /** Just "Mon" or "Dec 14", for a narrow cell; absent when the clear time is unknown. */
  day?: string;
};

export function waiverLabel(
  clearsAt: string | undefined,
  now: Date = new Date(),
): WaiverLabel {
  if (!clearsAt) return { short: "W", full: "On waivers, clear time unknown" };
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
  return { short: `W · ${day}`, full: `On waivers until ${full}`, day };
}
