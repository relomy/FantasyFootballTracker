// How "Your team" splits a roster: by position into starters and bench, with IR spots and
// players whose slot is unknown set apart (GLOSSARY.md "Roster slot").
import { groupByPos, POSITIONS } from "@/lib/format";
import { injuryOf } from "@/lib/injury";
import type { RosterPlayer } from "@/types/dtos";

export type PositionLineup = {
  position: string;
  starters: RosterPlayer[];
  bench: RosterPlayer[];
};

export type Lineup = {
  positions: PositionLineup[];
  reserve: RosterPlayer[];
  unknown: RosterPlayer[];
};

/** Whether a known injury status rules the player out; an unread status does not. */
function cantPlay({ injuryStatus }: RosterPlayer): boolean {
  const code =
    typeof injuryStatus === "object" && injuryStatus
      ? injuryStatus.state === "known" && injuryStatus.value
      : injuryStatus;
  return injuryOf(code || null)?.severity === "serious";
}

const ordered = (players: RosterPlayer[]): RosterPlayer[] =>
  groupByPos(players).flatMap(([, group]) => group);

export function teamLineup(players: RosterPlayer[]): Lineup {
  const starters = players.filter((p) => p.slot === "starter");
  const bench = players.filter((p) => p.slot === "bench");
  const of = (list: RosterPlayer[], position: string) =>
    ordered(
      list.filter((p) =>
        position === "Other"
          ? !POSITIONS.includes(p.position)
          : p.position === position,
      ),
    );
  return {
    positions: [...POSITIONS, "Other"]
      .map((position) => ({
        position,
        starters: of(starters, position).toSorted(
          (a, b) => Number(cantPlay(a)) - Number(cantPlay(b)),
        ),
        bench: of(bench, position),
      }))
      .filter((x) => x.starters.length + x.bench.length > 0),
    reserve: ordered(players.filter((p) => p.slot === "reserve")),
    unknown: ordered(
      players.filter((p) => p.slot === undefined || p.slot === "unknown"),
    ),
  };
}

const SUFFIX = /\s+(jr\.?|sr\.?|ii|iii|iv|v)$/i;

/** A surname, or a defence's nickname. */
function shortName({ fullName, position }: RosterPlayer): string {
  const words = fullName.replace(SUFFIX, "").split(" ");
  if (position === "DEF") return words.at(-1) ?? fullName;
  return words.slice(1).join(" ") || fullName;
}

/** Each player under the short name one line shows, in full where two would read the same. */
export function benchNames(
  players: RosterPlayer[],
): { player: RosterPlayer; name: string }[] {
  const short = players.map(shortName);
  return players.map((player, i) => {
    const name = short[i] ?? player.fullName;
    const shared = short.filter((s) => s === name).length > 1;
    return { player, name: shared ? player.fullName : name };
  });
}
