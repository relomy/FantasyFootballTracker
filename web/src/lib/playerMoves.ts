import type { ActivityEntry, ActivityMove } from "@/types/dtos";

export type PlayerMoveRow = { entry: ActivityEntry; move: ActivityMove };

/** The entries that move `playerId`, each with that move, in the order given (a league's feed is newest first). */
export function playerMoves(
  entries: ActivityEntry[],
  playerId: string,
): PlayerMoveRow[] {
  const rows: PlayerMoveRow[] = [];
  for (const entry of entries) {
    const move = entry.moves.find((m) => m.player.playerId === playerId);
    if (move) rows.push({ entry, move });
  }
  return rows;
}

/** "Added by Team", "Dropped by Team", "Traded from X to Y". */
export function moveSummary(entry: ActivityEntry, move: ActivityMove): string {
  if (entry.type === "trade") {
    const from = entry.moves.find((m) => m.teamId === move.fromTeamId);
    return from
      ? `Traded from ${from.teamName} to ${move.teamName}`
      : `Traded to ${move.teamName}`;
  }
  return move.kind === "add"
    ? `Added by ${move.teamName}`
    : `Dropped by ${move.teamName}`;
}

/** A claim's bid: "$12 bid", "$0 bid"; "waiver" when no amount is given. */
export const bidText = (amount: number | null | undefined): string =>
  typeof amount === "number" ? `$${amount} bid` : "waiver";

/** A claim's bid, or "commissioner"; empty for other entries. */
export function moveDetail(entry: ActivityEntry): string {
  if (entry.type === "waiverClaim") return bidText(entry.bidAmount);
  return entry.type === "commissioner" ? "commissioner" : "";
}
