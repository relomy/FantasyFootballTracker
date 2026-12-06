import { MarketList } from "./MarketList";
import { RosteredEverywhere } from "./RosteredEverywhere";
import { splitAdds } from "@/lib/crossReference";
import type { MarketLens } from "./marketLens";
import type { ConfiguredLeague, TrendingPlayer } from "@/types/dtos";

/** Trending adds cross-referenced to the leagues: worth a look, on the move (ownership unconfirmed), rostered. */
export function RisingView({
  adds,
  lens,
  league,
}: {
  adds: TrendingPlayer[];
  lens: MarketLens;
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
        lens={lens}
        empty="Nothing worth a look right now."
      />
      {split.onTheMove.length > 0 && (
        <MarketList
          title="On the move"
          hint="Trending up, but we could not confirm whether they are available or rostered."
          items={split.onTheMove}
          kind="add"
          lens={lens}
          empty=""
          startRank={moveStart}
        />
      )}
      <RosteredEverywhere
        items={split.rostered}
        lens={lens}
        startRank={moveStart + split.onTheMove.length}
        scope={league?.name ?? "every league"}
      />
    </>
  );
}
