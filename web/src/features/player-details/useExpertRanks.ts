// Each Expert panel's own rank of one player, never merged or averaged.
import { panelOf } from "@/lib/expertPanels";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { ExpertPanel, WaiverRankEntry, WaiverRanks } from "@/types/dtos";

export type ExpertRank =
  // `entry` is what the panel sent: its rank, note, FAAB range and page.
  | { state: "ranked"; rank: string; entry: WaiverRankEntry }
  // "unranked": the panel was read and has no rank, or has none to give.
  | { state: "unranked" | "unchecked" | "pending" };

export type ExpertRanks = Record<ExpertPanel, ExpertRank>;

type Read = { data?: WaiverRanks; isError: boolean };

type Who = { playerId?: string; position: string };

// Waiver rankings call a defense DST; player records call it DEF.
const listOf = (position: string) => (position === "DEF" ? "DST" : position);

// Only the player's own position list could have ranked them.
function rankInRead(
  data: WaiverRanks,
  { playerId, position }: Who,
): ExpertRank {
  if (data.state !== "ready") return { state: "unranked" };
  for (const r of data.positions) {
    if (r.state !== "ready") continue;
    const found = r.entries.find((e) => e.player?.playerId === playerId);
    if (found) return { state: "ranked", rank: found.waiverRank, entry: found };
  }
  const missed = data.positions.some(
    (r) => r.state === "unavailable" && r.position === listOf(position),
  );
  return { state: missed ? "unchecked" : "unranked" };
}

function rankOf(
  panel: ExpertPanel,
  { data, isError }: Read,
  who: Who,
): ExpertRank {
  if (isError) return { state: "unchecked" };
  if (!data) return { state: "pending" };
  // Only a panel with a key can be not configured; for any other it can't be told why.
  const failed =
    data.state === "unavailable" ||
    (data.state === "notConfigured" && !panelOf(panel).needsKey);
  return failed ? { state: "unchecked" } : rankInRead(data, who);
}

/**
 * Where each Expert panel ranks the player. With no player, or an Unmatched one, nothing is read
 * and every panel stays "pending".
 */
export function useExpertRanks(player: Who | undefined): ExpertRanks {
  const read = !!player?.playerId;
  const footballers = useWaiverRanks("fantasyFootballers", read);
  const pros = useWaiverRanks("fantasyPros", read);
  const of = (panel: ExpertPanel, answer: Read): ExpertRank =>
    player?.playerId ? rankOf(panel, answer, player) : { state: "pending" };
  return {
    fantasyFootballers: of("fantasyFootballers", footballers),
    fantasyPros: of("fantasyPros", pros),
  };
}
