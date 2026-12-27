import { useMemo, useState } from "react";
import { buildLeagueMeta } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { DEFAULT_PANEL } from "@/lib/expertPanels";
import type { ExpertPanel } from "@/types/dtos";
import type { Direction } from "@/features/player-rows/PlayerRows";

/** Rising, Falling (trending adds and drops) or Waiver ranks. */
export type MarketView = Direction | "waiverRanks";

/** The choices and configured leagues behind the Market page. */
export function useMarketState() {
  const [hours, setHours] = useState(24);
  const [tab, setTabKeepingPanel] = useState<MarketView>("waiverRanks");
  const [panel, setPanel] = useState<ExpertPanel>(DEFAULT_PANEL);
  const [selected, setSelected] = useState<string | null>(null);
  const leaguesData = useLeaguesQuery().data;
  const leagues = useMemo(() => leaguesData ?? [], [leaguesData]);
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);
  // Unlike setTabKeepingPanel, this also forgets the Expert panel: it is not remembered once Waiver ranks is left.
  const setTabForgettingPanel = (view: MarketView) => {
    setTabKeepingPanel(view);
    setPanel(DEFAULT_PANEL);
  };
  const choosePanel = (next: ExpertPanel) => {
    setPanel(next);
    window.scrollTo(0, 0);
  };
  return {
    panel,
    choosePanel,
    hours,
    setHours,
    tab,
    setTabForgettingPanel,
    selected,
    setSelected,
    leagues,
    meta,
  };
}
