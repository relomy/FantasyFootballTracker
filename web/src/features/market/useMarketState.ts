import { useMemo, useState } from "react";
import { buildLeagueMeta, leagueKey } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useTrendingPlayers } from "@/queries/trending";
import { DEFAULT_PANEL } from "./expertPanels";
import { NO_POSITION, positionsOf, type MarketFilter } from "./filters";
import type { ExpertPanel } from "@/types/dtos";
import type { MarketKind } from "./MarketRow";

/** Rising, Falling (trending adds and drops) or Waiver ranks. */
export type MarketView = MarketKind | "waiverRanks";

/** Controls, configured leagues and trending data behind the Market page. */
export function useMarketState() {
  const [hours, setHours] = useState(24);
  const [tab, setViewTab] = useState<MarketView>("add");
  const [panel, setPanel] = useState<ExpertPanel>(DEFAULT_PANEL);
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
  // The Expert panel is not remembered: leaving Waiver ranks forgets it.
  const setTab = (view: MarketView) => {
    setViewTab(view);
    setPanel(DEFAULT_PANEL);
  };
  return {
    panel,
    setPanel,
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
