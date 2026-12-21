// Display helpers shared by roster, market and player views.

export const POSITIONS = ["QB", "RB", "WR", "TE", "K", "DEF"];

export function compact(n: number): string {
  if (n >= 1e6) return `${(n / 1e6).toFixed(1)}M`;
  if (n >= 1e3) return `${Math.round(n / 1e3)}k`;
  return String(n);
}

/** "7-3", with "-1" appended for a positive tie count; null unless wins and losses are both present. */
export function formatRecord(t: {
  wins?: number | null;
  losses?: number | null;
  ties?: number | null;
}): string | null {
  if (t.wins == null || t.losses == null) return null;
  const base = `${t.wins}-${t.losses}`;
  return t.ties != null && t.ties > 0 ? `${base}-${t.ties}` : base;
}

/** Whole, grouped season points such as "1,142 pts"; halves round up. */
export function formatPointsFor(
  points: number | null | undefined,
): string | null {
  if (points == null) return null;
  // `|| 0` turns the -0 that rounding a small negative produces into 0.
  return `${(Math.round(points) || 0).toLocaleString("en-US")} pts`;
}

/** Record and points joined with " · "; null when neither is reported. */
export function formatStandings(
  t: Parameters<typeof formatRecord>[0] & {
    pointsFor?: number | null;
  },
): string | null {
  const parts = [formatRecord(t), formatPointsFor(t.pointsFor)].filter(
    (p): p is string => p !== null,
  );
  return parts.length ? parts.join(" · ") : null;
}

const byName = (a: { fullName: string }, b: { fullName: string }) =>
  a.fullName.localeCompare(b.fullName);

/** Players grouped by position in QB..DEF order; unknown positions land in "Other". */
export function groupByPos<P extends { position: string; fullName: string }>(
  players: P[],
): [string, P[]][] {
  const out: [string, P[]][] = [];
  for (const pos of POSITIONS) {
    const ps = players.filter((p) => p.position === pos).toSorted(byName);
    if (ps.length) out.push([pos, ps]);
  }
  const rest = players.filter((p) => !POSITIONS.includes(p.position));
  if (rest.length) out.push(["Other", rest.toSorted(byName)]);
  return out;
}

export const playerLink = (id: string): string =>
  `/player?playerId=${encodeURIComponent(id)}`;
