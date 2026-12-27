// The chosen cell's details: what the Expert panel's entry gives the details card.
import { expertRank } from "@/features/player-details/expertRank";
import {
  PlayerDetailsCard,
  type DetailsLeague,
} from "@/features/player-details/PlayerDetailsCard";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { ExpertPanel, FaabRange, WaiverRankEntry } from "@/types/dtos";
import { otherPanelOf, panelOf } from "./expertPanels";

function faabText(panel: ExpertPanel, faab: FaabRange | undefined) {
  if (!faab) return undefined;
  const { label, plural } = panelOf(panel);
  const { low, high } = faab;
  const bid = low === high ? `${low}` : `${low}–${high}`;
  return `${label} ${plural ? "suggest" : "suggests"} ${high === 0 ? "bidding nothing" : bid}`;
}

// The other panel's own rank, never merged with this one's.
function useAlso(panel: ExpertPanel, player: WaiverRankEntry["player"]) {
  const other = otherPanelOf(panel);
  const read = useWaiverRanks(other, !!player);
  if (!player) return undefined;
  const rank = expertRank(other, read, player);
  if (rank.state === "ranked") return `${panelOf(other).label} ${rank.rank}`;
  return rank.state === "unchecked"
    ? `Couldn't check ${panelOf(other).label}`
    : undefined;
}

export function WaiverDetails({
  panel,
  entry,
  leagues,
}: {
  panel: ExpertPanel;
  entry: WaiverRankEntry;
  leagues: DetailsLeague[];
}) {
  const also = useAlso(panel, entry.player);
  return (
    <PlayerDetailsCard
      player={entry.player ?? entry.unmatched}
      leagues={leagues}
      faab={faabText(panel, entry.faabRange)}
      also={also}
      note={entry.expertNote}
      page={
        entry.playerPageUrl
          ? {
              href: entry.playerPageUrl,
              label: `${panelOf(panel).label} page`,
            }
          : undefined
      }
    />
  );
}
