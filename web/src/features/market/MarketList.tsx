import { MarketRow, type MarketKind } from "./MarketRow";
import type { MarketLens } from "./marketLens";
import type { TrendingPlayer } from "@/types/dtos";

/** A titled, ranked list of trending players; `empty` is shown when there are none. */
export function MarketList({
  title,
  hint,
  items,
  kind,
  lens,
  empty,
  startRank = 1,
  dim = false,
}: {
  title: string;
  hint?: string;
  items: TrendingPlayer[];
  kind: MarketKind;
  lens: MarketLens;
  empty: string;
  startRank?: number;
  dim?: boolean;
}) {
  return (
    <section aria-label={title} className="mt-5">
      <h2 className="text-sm font-semibold">
        {title}{" "}
        <span className="font-normal text-muted-foreground">
          {"·"} {items.length}
        </span>
      </h2>
      {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
      <ol className="mt-2 divide-y divide-border overflow-hidden rounded-xl border border-border bg-card">
        {items.map((item, i) => (
          <MarketRow
            key={item.player.playerId}
            item={item}
            rank={startRank + i}
            kind={kind}
            lens={lens}
            dim={dim}
          />
        ))}
        {items.length === 0 && (
          <li className="px-4 py-6 text-center text-sm text-muted-foreground">
            {empty}
          </li>
        )}
      </ol>
    </section>
  );
}
