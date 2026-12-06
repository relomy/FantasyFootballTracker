import { MarketList } from "./MarketList";
import { RosteredEverywhere } from "./RosteredEverywhere";
import { splitAdds } from "@/lib/crossReference";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";
import type { ConfiguredLeague, TrendingPlayer } from "@/types/dtos";

/** Trending adds cross-referenced to the leagues: worth a look, on the move (ownership unconfirmed), rostered. */
export function RisingView({
  adds,
  meta,
  viewingAs,
  league,
}: {
  adds: TrendingPlayer[];
  meta: LeagueMetaMap;
  viewingAs: ViewingAsTeams;
  league: ConfiguredLeague | null;
}) {
  const split = splitAdds(adds, league?.leagueId);
  const moveStart = split.worthALook.length + 1;
  return (
    <>
      <MarketList
        title="Worth a look"
        hint={
          league
            ? `Trending up and available in ${league.name}.`
            : "Trending up and available in at least one of your leagues."
        }
        items={split.worthALook}
        kind="add"
        meta={meta}
        viewingAs={viewingAs}
        empty="Nothing worth a look right now."
      />
      {split.onTheMove.length > 0 && (
        <MarketList
          title="On the move"
          hint="Trending up, but we could not confirm whether they are available or rostered."
          items={split.onTheMove}
          kind="add"
          meta={meta}
          viewingAs={viewingAs}
          empty=""
          startRank={moveStart}
        />
      )}
      <RosteredEverywhere
        items={split.rostered}
        meta={meta}
        viewingAs={viewingAs}
        startRank={moveStart + split.onTheMove.length}
        scope={league?.name ?? "every league"}
      />
    </>
  );
}
