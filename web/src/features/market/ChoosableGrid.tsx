// The Waiver ranks grid with a player to choose, and where their details go.
import { useId } from "react";
import type { StandingOf } from "@/features/standing/useStandings";
import { useMediaQuery } from "@/hooks/useMediaQuery";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { ReadyWaiverRanks, WaiverRankEntry } from "@/types/dtos";
import { WaiverDetails } from "./WaiverDetails";
import { useChosenRow } from "@/hooks/useChosenRow";
import { WaiverGrid } from "./WaiverGrid";

/** From 1024px the details sit beside the grid and stay in view; below it, under the chosen row. */
export function ChoosableGrid({
  ranks,
  leagues,
  standingOf,
}: {
  ranks: ReadyWaiverRanks;
  leagues: LabelledLeague[];
  standingOf: StandingOf<WaiverRankEntry>;
}) {
  const [chosen, choose] = useChosenRow();
  const wide = useMediaQuery("(min-width: 1024px)");
  const detailsId = useId();
  const entry = ranks.positions
    .flatMap((r) => (r.state === "ready" ? r.entries : []))
    .find((e) => e.waiverRank === chosen);
  const details = entry && (
    <WaiverDetails
      key={entry.waiverRank}
      panel={ranks.panel}
      entry={entry}
      leagues={leagues.map((l) => ({
        ...l,
        ...standingOf(entry, l.league),
      }))}
    />
  );
  return (
    <div className="relative lg:min-h-[560px]">
      <WaiverGrid
        positions={ranks.positions}
        leagues={leagues}
        standingOf={standingOf}
        chosen={entry?.waiverRank}
        onChoose={choose}
        detailsId={detailsId}
        below={wide ? undefined : details}
      />
      {wide && (
        <aside
          aria-label="Player details"
          className="absolute inset-y-0 left-full ml-7 w-[372px]"
        >
          <div
            id={detailsId}
            className="sticky top-4 max-h-[calc(100dvh-2rem)] overflow-y-auto"
          >
            {details ?? (
              <p className="p-5 text-[15px] text-muted-foreground">
                Choose a player to see details here.
              </p>
            )}
          </div>
        </aside>
      )}
    </div>
  );
}
