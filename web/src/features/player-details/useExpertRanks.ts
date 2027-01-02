// Each Expert panel's own rank of one player, never merged or averaged.
import { panelOf } from "@/lib/expertPanels";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type {
  ExpertPanel,
  ReadyWaiverRanking,
  ReadyWaiverRanks,
  WaiverRankEntry,
  WaiverRanks,
} from "@/types/dtos";

export type ExpertRank =
  // `entry` is what the panel sent: its rank, note, FAAB range and page.
  // `stale`: a later refresh of the panel or of the list that ranked them failed.
  | { state: "ranked"; rank: string; stale: boolean; entry: WaiverRankEntry }
  // "unranked": the panel was read and doesn't rank the player.
  // "notOut", "offseason", "notSetUp": the panel has no ranks to read.
  | {
      state:
        | "unranked"
        | "notOut"
        | "offseason"
        | "notSetUp"
        | "unchecked"
        | "pending";
    };

export type ExpertRanks = Record<ExpertPanel, ExpertRank>;

type Read = { data?: WaiverRanks; isError: boolean };

type Who = { playerId?: string; position: string };

// Waiver rankings call a defense DST; player records call it DEF.
const listOf = (position: string) => (position === "DEF" ? "DST" : position);

// Stale when either the panel's answer or the list that ranked them is.
const rankedAt = (
  entry: WaiverRankEntry,
  answer: ReadyWaiverRanks,
  list: ReadyWaiverRanking,
): ExpertRank => ({
  state: "ranked",
  rank: entry.waiverRank,
  stale: answer.isStale || list.isStale,
  entry,
});

// Only the player's own position list could have ranked them.
function rankInRead(
  data: ReadyWaiverRanks,
  { playerId, position }: Who,
): ExpertRank {
  for (const r of data.positions) {
    if (r.state !== "ready") continue;
    const found = r.entries.find((e) => e.player?.playerId === playerId);
    if (found) return rankedAt(found, data, r);
  }
  const own = data.positions.find((r) => r.position === listOf(position));
  if (own?.state === "unavailable") return { state: "unchecked" };
  return { state: own?.state === "notPublished" ? "notOut" : "unranked" };
}

function rankOf(
  panel: ExpertPanel,
  { data, isError }: Read,
  who: Who,
): ExpertRank {
  if (isError) return { state: "unchecked" };
  if (!data) return { state: "pending" };
  switch (data.state) {
    case "ready":
      return rankInRead(data, who);
    case "notPublished":
      return { state: "notOut" };
    case "offseason":
      return { state: "offseason" };
    case "notConfigured":
      // Only a panel with a key can be not set up; for any other it can't be told why.
      return { state: panelOf(panel).needsKey ? "notSetUp" : "unchecked" };
    default:
      return { state: "unchecked" };
  }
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
