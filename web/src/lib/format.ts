// Display helpers shared by roster, market and player views.
import type { OwnershipAvailability, Player } from "@/types/dtos";

export const POSITIONS = ["QB", "RB", "WR", "TE", "K", "DEF"];

export function compact(n: number): string {
  if (n >= 1e6) return `${(n / 1e6).toFixed(1)}M`;
  if (n >= 1e3) return `${Math.round(n / 1e3)}k`;
  return String(n);
}

/** Players grouped by position in QB..DEF order; unknown positions land in "Other". */
export function groupByPos(players: Player[]): [string, Player[]][] {
  const byName = (a: Player, b: Player) => a.fullName.localeCompare(b.fullName);
  const out: [string, Player[]][] = [];
  for (const pos of POSITIONS) {
    const ps = players.filter((p) => p.position === pos).sort(byName);
    if (ps.length) out.push([pos, ps]);
  }
  const rest = players.filter((p) => !POSITIONS.includes(p.position));
  if (rest.length) out.push(["Other", rest.sort(byName)]);
  return out;
}

export const AVAILABILITY_LABEL: Record<OwnershipAvailability, string> = {
  available: "Available",
  availableInSome: "Partly",
  owned: "Owned",
  unknown: "Unknown",
};

export const playerLink = (id: string): string =>
  `/player?playerId=${encodeURIComponent(id)}`;
