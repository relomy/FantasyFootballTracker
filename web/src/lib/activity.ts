import type { ActivityEntry, ActivityMove } from "@/types/dtos";

/** The calendar day of `at` in `timeZone`, comparable ("2026-11-03"). */
function dayKey(at: Date, timeZone?: string): string {
  return new Intl.DateTimeFormat("en-CA", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    timeZone,
  }).format(at);
}

/** "Fri 25": the two weeks shown never hold the same one twice. */
function dayLabel(at: Date, timeZone?: string): string {
  const parts = new Intl.DateTimeFormat("en-US", {
    weekday: "short",
    day: "numeric",
    timeZone,
  }).formatToParts(at);
  const get = (t: string) => parts.find((p) => p.type === t)?.value ?? "";
  return `${get("weekday")} ${get("day")}`;
}

export type ActivityDay = {
  key: string;
  label: string;
  entries: ActivityEntry[];
};

/** Splits entries (already newest first) into consecutive calendar days in `timeZone`. */
export function groupActivityByDay(
  entries: ActivityEntry[],
  timeZone?: string,
): ActivityDay[] {
  const days: ActivityDay[] = [];
  for (const e of entries) {
    const at = new Date(e.at);
    const key = dayKey(at, timeZone);
    const last = days[days.length - 1];
    if (last && last.key === key) last.entries.push(e);
    else days.push({ key, label: dayLabel(at, timeZone), entries: [e] });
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
