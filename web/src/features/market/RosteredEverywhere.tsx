import { useState } from "react";
import { ChevronDown } from "lucide-react";
import { MarketList } from "./MarketList";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";
import type { TrendingPlayer } from "@/types/dtos";

/** Trending players already rostered, tucked away and collapsed by default. */
export function RosteredEverywhere({
  items,
  meta,
  viewingAs,
  startRank,
  scope,
}: {
  items: TrendingPlayer[];
  meta: LeagueMetaMap;
  viewingAs: ViewingAsTeams;
  startRank: number;
  scope: string;
}) {
  const [open, setOpen] = useState(false);
  if (items.length === 0) return null;
  return (
    <div className="mt-4">
      <button
        type="button"
        onClick={() => setOpen((o) => !o)}
        aria-expanded={open}
        className="flex items-center gap-2 text-sm text-muted-foreground"
      >
        <ChevronDown
          size={16}
          className={`transition-transform ${open ? "" : "-rotate-90"}`}
        />
        Rostered in {scope} ({items.length})
      </button>
      {open && (
        <MarketList
          title={`Rostered in ${scope}`}
          items={items}
          kind="add"
          meta={meta}
          viewingAs={viewingAs}
          empty=""
          startRank={startRank}
          dim
        />
      )}
    </div>
  );
}
