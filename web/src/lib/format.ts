// Display helpers shared by roster, market and player views.

export const POSITIONS = ["QB", "RB", "WR", "TE", "K", "DEF"];

export function compact(n: number): string {
  if (n >= 1e6) return `${(n / 1e6).toFixed(1)}M`;
  if (n >= 1e3) return `${Math.round(n / 1e3)}k`;
  return String(n);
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
