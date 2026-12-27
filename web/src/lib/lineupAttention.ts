// Who in a team needs attention, how badly, and who could replace them: the one rule behind
// "Fix your lineup" and "Others are dropping". A value that couldn't be read is never taken
// as healthy (ADR 0004).
import { groupByPos } from "@/lib/format";
import { injuryOf, injuryRead, type Injury } from "@/lib/injury";
import type { SleeperCount } from "@/lib/sleeperCounts";
import type { ByeReason, InjuryReason, RosterPlayer } from "@/types/dtos";

/** Worst first. */
const PROBLEMS = [
  "cantPlay",
  "bye",
  "doubtful",
  "questionable",
  "unchecked",
] as const;

export type Problem = (typeof PROBLEMS)[number];

export type Flagged = {
  player: RosterPlayer;
  /** The worst thing known about them; "unchecked" when nothing bad is known but a read failed. */
  problem: Problem;
  injury: Injury | null;
  /** Known to be on a bye this week. */
  onBye: boolean;
  /** What couldn't be read, whatever the problem. */
  notRead: { injury?: InjuryReason; bye?: ByeReason };
  /** Bench players at their position: known healthy and playing, or not known either way. */
  cover: { healthy: RosterPlayer[]; unchecked: RosterPlayer[] };
};

export type LineupAttention = {
  /** "clear" only when every starter was read and is fine. */
  verdict: "fix" | "check" | "clear";
  /** Starters needing attention, worst first. */
  starters: Flagged[];
  /** Players the provider couldn't place, so they may or may not be starting. */
  unplaced: RosterPlayer[];
};

const ordered = (players: RosterPlayer[]): RosterPlayer[] =>
  groupByPos(players).flatMap(([, group]) => group);

/** Known to be available: a clean injury status and no bye. Null when a read can't tell. */
function available({
  injuryStatus,
  byeThisWeek,
}: RosterPlayer): boolean | null {
  const injury = injuryRead(injuryStatus);
  if (injury.known && injury.code) return false;
  if (byeThisWeek?.state === "known" && byeThisWeek.value) return false;
  return injury.known && byeThisWeek?.state === "known" ? true : null;
}

function problemOf(
  injury: Injury | null,
  onBye: boolean,
  unread: boolean,
): Problem | null {
  if (injury?.severity === "serious") return "cantPlay";
  if (onBye) return "bye";
  if (injury) return injury.code === "D" ? "doubtful" : "questionable";
  return unread ? "unchecked" : null;
}

function flag(player: RosterPlayer, bench: RosterPlayer[]): Flagged | null {
  const read = injuryRead(player.injuryStatus);
  const bye = player.byeThisWeek;
  const injury = read.known ? injuryOf(read.code) : null;
  const notRead = {
    ...(!read.known && { injury: read.reason }),
    ...(bye?.state === "unknown" && { bye: bye.reason }),
  };
  const onBye = bye?.state === "known" && bye.value;
  const problem = problemOf(
    injury,
    onBye,
    !read.known || bye?.state === "unknown",
  );
  if (!problem) return null;
  const same = bench.filter((p) => p.position === player.position);
  return {
    player,
    problem,
    injury,
    onBye,
    notRead,
    cover: {
      healthy: same.filter((p) => available(p) === true),
      unchecked: same.filter((p) => available(p) === null),
    },
  };
}

export function lineupAttention(players: RosterPlayer[]): LineupAttention {
  const bench = ordered(players.filter((p) => p.slot === "bench"));
  const starters = ordered(players.filter((p) => p.slot === "starter"))
    .flatMap((p) => flag(p, bench) ?? [])
    .toSorted(
      (a, b) => PROBLEMS.indexOf(a.problem) - PROBLEMS.indexOf(b.problem),
    );
  const unplaced = ordered(
    players.filter((p) => p.slot === undefined || p.slot === "unknown"),
  );
  const broken = starters.some(
    (s) => s.problem === "cantPlay" || s.problem === "bye",
  );
  const doubt = starters.length + unplaced.length > 0;
  return {
    verdict: broken ? "fix" : doubt ? "check" : "clear",
    starters,
    unplaced,
  };
}

export type Dropped = { player: RosterPlayer; drop: SleeperCount };

/**
 * The team's players that others are dropping, any slot but IR spots, biggest first. A player
 * only in the 7d list was dropped less today than anyone in the 24h one, so they come after.
 */
export function beingDropped(
  players: RosterPlayer[],
  countsOf: (playerId: string) => SleeperCount[],
): Dropped[] {
  return players
    .filter((p) => p.slot !== "reserve")
    .flatMap((player) => {
      const drop = countsOf(player.playerId).find((c) => c.kind === "drop");
      return drop ? [{ player, drop }] : [];
    })
    .toSorted(
      (a, b) =>
        Number(a.drop.week) - Number(b.drop.week) ||
        b.drop.count - a.drop.count,
    );
}
