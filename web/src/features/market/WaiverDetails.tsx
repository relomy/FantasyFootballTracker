// The chosen cell's details: what the Expert panel's entry gives the details card.
import {
  PlayerDetailsCard,
  type DetailsLeague,
} from "@/features/player-details/PlayerDetailsCard";
import type { ExpertPanel, WaiverRankEntry } from "@/types/dtos";
import { panelOf } from "@/lib/expertPanels";
import { faabText } from "@/lib/faab";

export function WaiverDetails({
  panel,
  entry,
  leagues,
}: {
  panel: ExpertPanel;
  entry: WaiverRankEntry;
  leagues: DetailsLeague[];
}) {
  return (
    <PlayerDetailsCard
      player={entry.player ?? entry.unmatched}
      leagues={leagues}
      faab={faabText(panel, entry.faabRange)}
      panel={panel}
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
