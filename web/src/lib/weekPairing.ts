// Your starters beside your opponent's, by position. The two sides keep their roster order and a
// side with fewer at a position is left blank.
import { POSITIONS } from "@/lib/format";
import type { Player, RosterPlayer } from "@/types/dtos";

export type Pairing = {
  position: string;
  mine: RosterPlayer | null;
  theirs: Player | null;
};

export function pairStarters(
  roster: RosterPlayer[],
  theirs: Player[],
): Pairing[] {
  const mine = roster.filter((p) => p.slot === "starter");
  const positions = new Set([
    ...POSITIONS,
    ...[...mine, ...theirs].map((p) => p.position),
  ]);
  return [...positions].flatMap((position) => {
    const ours = mine.filter((p) => p.position === position);
    const other = theirs.filter((p) => p.position === position);
    return Array.from(
      { length: Math.max(ours.length, other.length) },
      (_, i) => ({
        position,
        mine: ours[i] ?? null,
        theirs: other[i] ?? null,
      }),
    );
  });
}
