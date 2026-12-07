import type { ActivityEntry, ActivityMove } from "@/types/dtos";

export type PlayerMoveRow = { entry: ActivityEntry; move: ActivityMove };

/** The entries that move `playerId`, newest first. */
export function playerMoves(
  entries: ActivityEntry[],
  playerId: string,
): PlayerMoveRow[] {
  const rows: PlayerMoveRow[] = [];
  for (const entry of entries) {
    const move = entry.moves.find((m) => m.player.playerId === playerId);
    if (move) rows.push({ entry, move });
  }
  return rows.toSorted(
    (a, b) => Date.parse(b.entry.at) - Date.parse(a.entry.at),
  );
}

/** "Added by Team · waiver ($12)", "Dropped by Team", "Traded from X to Y". */
export function moveSummary(entry: ActivityEntry, playerId: string): string {
  const move = entry.moves.find((m) => m.player.playerId === playerId);
  if (!move) return "";
  if (entry.type === "trade") {
    const from = entry.moves.find((m) => m.teamId === move.fromTeamId);
    return from
      ? `Traded from ${from.teamName} to ${move.teamName}`
      : `Traded to ${move.teamName}`;
  }
  const base =
    move.kind === "add"
      ? `Added by ${move.teamName}`
      : `Dropped by ${move.teamName}`;
  if (entry.type === "waiverClaim") {
    return typeof entry.bidAmount === "number" && entry.bidAmount > 0
      ? `${base} · waiver ($${entry.bidAmount})`
      : `${base} · waiver`;
  }
  return entry.type === "commissioner" ? `${base} · commissioner` : base;
}
