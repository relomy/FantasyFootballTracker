import type { ActivityEntry, ActivityMove, ActivityType } from "@/types/dtos";

export const ACTIVITY_TYPE_LABEL: Record<ActivityType, string> = {
  waiverClaim: "Waiver",
  freeAgentAdd: "Free agent",
  drop: "Drop",
  trade: "Trade",
  commissioner: "Commissioner",
};

/** "15:42" in the viewer's time zone (or `timeZone`, for tests). */
export function formatActivityTime(at: string, timeZone?: string): string {
  return new Intl.DateTimeFormat("en-US", {
    hour: "2-digit",
    hourCycle: "h23",
    minute: "2-digit",
    timeZone,
  }).format(new Date(at));
}

/** The calendar day of `at` in `timeZone`, comparable ("2026-11-03"). */
function dayKey(at: Date, timeZone?: string): string {
  return new Intl.DateTimeFormat("en-CA", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    timeZone,
  }).format(at);
}

/** The day before a "YYYY-MM-DD" key; calendar arithmetic, so DST day lengths don't matter. */
function previousDayKey(key: string): string {
  const utcMidnight = Date.parse(`${key}T00:00:00Z`);
  return new Date(utcMidnight - 24 * 3_600_000).toISOString().slice(0, 10);
}

/** "Tue Oct 27". */
function dayLabel(at: Date, timeZone?: string): string {
  const parts = new Intl.DateTimeFormat("en-US", {
    weekday: "short",
    month: "short",
    day: "numeric",
    timeZone,
  }).formatToParts(at);
  const get = (t: string) => parts.find((p) => p.type === t)?.value ?? "";
  return `${get("weekday")} ${get("month")} ${get("day")}`;
}

export type ActivityDay = {
  key: string;
  label: string;
  entries: ActivityEntry[];
};

/**
 * Splits entries (already newest first) into consecutive calendar days in `timeZone`, labelled
 * "Today", "Yesterday" or "Tue Oct 27" relative to `now`.
 */
export function groupActivityByDay(
  entries: ActivityEntry[],
  now: Date,
  timeZone?: string,
): ActivityDay[] {
  const today = dayKey(now, timeZone);
  const yesterday = previousDayKey(today);
  const days: ActivityDay[] = [];
  for (const e of entries) {
    const at = new Date(e.at);
    const key = dayKey(at, timeZone);
    const last = days[days.length - 1];
    if (last && last.key === key) {
      last.entries.push(e);
      continue;
    }
    const label =
      key === today
        ? "Today"
        : key === yesterday
          ? "Yesterday"
          : dayLabel(at, timeZone);
    days.push({ key, label, entries: [e] });
  }
  return days;
}

/** One team's side of an entry: what it got, and the picks that went to it. */
export type ActivitySide = {
  teamId: string;
  teamName: string;
  moves: ActivityMove[];
  picks: { season: number; round: number }[];
};

/**
 * The teams an entry touches, in order of first appearance, each with its own moves. A trade's
 * picks go to the receiving team; a team that only received picks is named from `teamNames`
 * (picks carry ids alone), else by its id.
 */
export function activitySides(
  entry: ActivityEntry,
  teamNames: Record<string, string> = {},
): ActivitySide[] {
  const sides = new Map<string, ActivitySide>();
  const sideOf = (teamId: string, teamName: string): ActivitySide => {
    const known = sides.get(teamId);
    if (known) return known;
    const side = { teamId, teamName, moves: [], picks: [] };
    sides.set(teamId, side);
    return side;
  };
  for (const m of entry.moves) sideOf(m.teamId, m.teamName).moves.push(m);
  for (const p of entry.picks ?? []) {
    sideOf(p.toTeamId, teamNames[p.toTeamId] ?? p.toTeamId).picks.push({
      season: p.season,
      round: p.round,
    });
  }
  return [...sides.values()];
}
