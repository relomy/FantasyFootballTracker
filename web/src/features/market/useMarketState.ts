import { useMemo, useState } from "react";
import { buildLeagueMeta, leagueKey } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useTrendingPlayers } from "@/queries/trending";
import { NO_POSITION, positionsOf, type MarketFilter } from "./filters";
import type { MarketKind } from "./MarketRow";

/** Rising, Falling (trending adds and drops) or Waiver ranks. */
export type MarketView = MarketKind | "waiverRanks";

/** Controls, configured leagues and trending data behind the Market page. */
export function useMarketState() {
  const [hours, setHours] = useState(24);
  const [tab, setTab] = useState<MarketView>("add");
  const [selected, setSelected] = useState<string | null>(null);
  const [filter, setFilter] = useState<MarketFilter>({
    query: "",
    position: NO_POSITION,
  });
  const trending = useTrendingPlayers(hours);
  const leaguesData = useLeaguesQuery().data;
  const leagues = useMemo(() => leaguesData ?? [], [leaguesData]);
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);
  const league =
    leagues.find((l) => leagueKey(l.provider, l.leagueId) === selected) ?? null;
  const positions = positionsOf([
    ...(trending.data?.adds.items ?? []),
    ...(trending.data?.drops.items ?? []),
  ]);
  return {
    hours,
    setHours,
    tab,
    setTab,
    selected,
    setSelected,
    filter,
    setFilter,
    trending,
    leagues,
    meta,
    league,
    positions,
  };
}
