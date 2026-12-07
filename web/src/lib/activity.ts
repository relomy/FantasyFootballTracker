import type { ActivityEntry, ActivityMove, ActivityType } from "@/types/dtos";

export const ACTIVITY_TYPE_LABEL: Record<ActivityType, string> = {
  waiverClaim: "Waiver",
  freeAgentAdd: "Free agent",
  drop: "Drop",
  trade: "Trade",
  commissioner: "Commissioner",
};

/** "Nov 3, 3:42 PM" in the viewer's time zone (or `timeZone`, for tests). */
export function formatActivityTime(at: string, timeZone?: string): string {
  return new Intl.DateTimeFormat("en-US", {
    month: "short",
    day: "numeric",
    hour: "numeric",
    minute: "2-digit",
    timeZone,
  }).format(new Date(at));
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
