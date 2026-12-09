import { MarketList } from "./MarketList";
import type { MarketLens } from "./marketLens";
import { RosteredToggle } from "./RosteredToggle";
import type { TrendingPlayer } from "@/types/dtos";

/** Trending players already rostered, tucked away and collapsed by default. */
export function RosteredEverywhere({
  items,
  lens,
  startRank,
  scope,
}: {
  items: TrendingPlayer[];
  lens: MarketLens;
  startRank: number;
  scope: string;
}) {
  return (
    <RosteredToggle scope={scope} count={items.length}>
      <MarketList
        title={`Rostered in ${scope}`}
        items={items}
        kind="add"
        lens={lens}
        empty=""
        startRank={startRank}
        dim
      />
    </RosteredToggle>
  );
}
