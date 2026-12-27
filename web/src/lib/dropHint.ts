// The drop hint (#357): a bench player on the Viewing-as team who is in Sleeper's most-dropped
// list. Never a starter, a player in an IR spot or a player with an IR status.
import { sleeperCounts } from "@/lib/sleeperCounts";
import type { RosterPlayer, TrendingPlayers } from "@/types/dtos";

export type DropHint =
  | { state: "candidate"; player: RosterPlayer; count: number; week: boolean }
  | { state: "none" }
  // A read failed, so a candidate can be neither named nor ruled out.
  | { state: "unchecked" };

const statusOf = (p: RosterPlayer) =>
  typeof p.injuryStatus === "object" && p.injuryStatus
    ? p.injuryStatus
    : { state: "known" as const, value: p.injuryStatus ?? null };

// Whether a dropped player may be named; null when the roster can't tell.
function eligible(p: RosterPlayer): boolean | null {
  const status = statusOf(p);
  if (p.slot === "starter" || p.slot === "reserve") return false;
  if (status.state === "known" && status.value === "IR") return false;
  return p.slot === "bench" && status.state === "known" ? true : null;
}

/**
 * `day` and `week` are Sleeper's 24h and 7d trending lists; undefined when the read failed.
 * A 24h count outranks a 7d-only one: counts from different windows are never compared.
 */
export function dropHint(
  team: RosterPlayer[],
  day: TrendingPlayers | undefined,
  week: TrendingPlayers | undefined,
): DropHint {
  const counts = sleeperCounts(day, week);
  const dropped = team.flatMap((player) =>
    counts
      .of(player.playerId)
      .filter((c) => c.kind === "drop")
      .map((c) => ({ player, count: c.count, week: c.week })),
  );
  const [best] = dropped
    .filter((d) => eligible(d.player) === true)
    .toSorted((a, b) => Number(a.week) - Number(b.week) || b.count - a.count);
  if (best) return { state: "candidate", ...best };
  const unsure =
    !day ||
    !week ||
    day.drops.isUnavailable ||
    week.drops.isUnavailable ||
    dropped.some((d) => eligible(d.player) === null);
  return { state: unsure ? "unchecked" : "none" };
}
