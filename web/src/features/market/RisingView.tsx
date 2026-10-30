import { MarketList } from "./MarketList";
import { RosteredEverywhere } from "./RosteredEverywhere";
import { splitAdds } from "@/lib/crossReference";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { TrendingPlayer } from "@/types/dtos";

/** Trending adds cross-referenced to the leagues: worth a look, on the move, rostered. */
export function RisingView({
  adds,
  meta,
  leagueId,
  leagueName,
}: {
  adds: TrendingPlayer[];
  meta: LeagueMetaMap;
  leagueId?: string;
  leagueName?: string;
}) {
  const split = splitAdds(adds, leagueId);
  const moveStart = split.worthALook.length + 1;
  return (
    <>
      <MarketList
        title="Worth a look"
        hint={
          leagueName
            ? `Trending up and free in ${leagueName}.`
            : "Trending up and free in at least one of your leagues."
        }
        items={split.worthALook}
        kind="add"
        meta={meta}
        empty="Nothing worth a look right now."
      />
      {split.onTheMove.length > 0 && (
        <MarketList
          title="On the move"
          hint="Trending up, but free or rostered status is unknown or mixed."
          items={split.onTheMove}
          kind="add"
          meta={meta}
          empty=""
          startRank={moveStart}
        />
      )}
      <RosteredEverywhere
        items={split.rostered}
        meta={meta}
        startRank={moveStart + split.onTheMove.length}
        scope={leagueName ?? "every league"}
      />
    </>
  );
}
