import { availableInLabel, worthALook } from "@/lib/crossReference";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import type { LeagueState } from "@/lib/ownershipStates";
import type { Recent } from "@/lib/recents";
import type { ConfiguredLeague, TrendingPlayers } from "@/types/dtos";
import { BeingDropped } from "./BeingDropped";
import { Recents } from "./Recents";
import { StateChip } from "./StateChip";
import { TrendingList, type TrendingRow } from "./TrendingList";

type Props = {
  trending: TrendingPlayers | undefined;
  meta: LeagueMetaMap;
  leagues: ConfiguredLeague[];
  recents: Recent[];
  onClearRecents: () => void;
};

function worthRows(t: TrendingPlayers | undefined, meta: LeagueMetaMap) {
  return worthALook(t?.adds.items ?? [], { limit: 6 }).map(
    (i): TrendingRow => ({
      player: i.player,
      delta: { count: i.activityCount, dir: "add" },
      chips: (
        <>
          <span className="text-[11px] text-muted-foreground">
            {availableInLabel(i.ownership)}
          </span>
          {i.ownership?.availableIn.map((a) => {
            const m = meta[leagueKey(a.provider, a.leagueId)];
            const state: LeagueState =
              a.state === "onWaivers"
                ? { ...a, state: "waivers", clearsAt: a.waiverClearsAt }
                : { ...a, state: "freeAgent" };
            return m ? (
              <StateChip key={a.provider + a.leagueId} meta={m} state={state} />
            ) : null;
          })}
        </>
      ),
    }),
  );
}

/** Players page before any search: recents, what to pick up, who is being cut. */
export function EmptyState({
  trending,
  meta,
  leagues,
  recents,
  onClearRecents,
}: Props) {
  return (
    <>
      <Recents recents={recents} onClear={onClearRecents} />
      <TrendingList
        title="Worth a look"
        hint="Trending in the last 24h and available in at least one of your leagues."
        rows={worthRows(trending, meta)}
        empty="Nothing trending is available right now."
      />
      <BeingDropped
        drops={trending?.drops.items ?? []}
        meta={meta}
        leagues={leagues}
      />
    </>
  );
}
