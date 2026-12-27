// The drop hint (#357): a bench player on the Viewing-as team who is in Sleeper's most-dropped
// list. Never a starter, a player in an IR spot or a player with an IR status.
import { injuryRead } from "@/lib/injury";
import type { RosterPlayer, TrendingPlayers } from "@/types/dtos";

export type DropHint =
  | { state: "candidate"; player: RosterPlayer; count: number; week: boolean }
  | { state: "none" }
  // A read failed, so a candidate can be neither named nor ruled out.
  | { state: "unchecked" };

const droppedIn = (list: TrendingPlayers | undefined, playerId: string) =>
  list?.drops.items.find((t) => t.player.playerId === playerId)?.activityCount;

// The 7d count when the player is in that list, else the 24h one.
function dropsOf(
  player: RosterPlayer,
  day: TrendingPlayers | undefined,
  week: TrendingPlayers | undefined,
) {
  const sevenDay = droppedIn(week, player.playerId);
  const count = sevenDay ?? droppedIn(day, player.playerId);
  return count === undefined
    ? []
    : [{ player, count, week: sevenDay !== undefined }];
}

// Whether a dropped player may be named; null when the roster can't tell.
function eligible(p: RosterPlayer): boolean | null {
  const injury = injuryRead(p.injuryStatus);
  if (p.slot === "starter" || p.slot === "reserve") return false;
  if (injury.known && injury.code === "IR") return false;
  return p.slot === "bench" && injury.known ? true : null;
}

/**
 * `day` and `week` are Sleeper's 24h and 7d trending lists; undefined when the read failed.
 * Everyone in the 7d list outranks a 24h-only player: counts from different windows are never
 * compared.
 */
export function dropHint(
  team: RosterPlayer[],
  day: TrendingPlayers | undefined,
  week: TrendingPlayers | undefined,
): DropHint {
  const dropped = team.flatMap((player) => dropsOf(player, day, week));
  const [best] = dropped
    .filter((d) => eligible(d.player) === true)
    .toSorted((a, b) => Number(b.week) - Number(a.week) || b.count - a.count);
  if (best) return { state: "candidate", ...best };
  const unsure =
    !day ||
    !week ||
    day.drops.isUnavailable ||
    week.drops.isUnavailable ||
    dropped.some((d) => eligible(d.player) === null);
  return { state: unsure ? "unchecked" : "none" };
}
