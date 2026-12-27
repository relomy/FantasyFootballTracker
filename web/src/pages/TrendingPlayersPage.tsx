import { LeagueChips } from "@/components/LeagueChips";
import { MarketTabs } from "@/features/market/MarketTabs";
import { SegmentedControl } from "@/features/market/SegmentedControl";
import { TrendingView } from "@/features/market/TrendingView";
import { WaiverRanksView } from "@/features/market/WaiverRanksView";
import { useMarketState } from "@/features/market/useMarketState";
import { EXPERT_PANELS } from "@/lib/expertPanels";
import { labelLeagues } from "@/lib/leagueMeta";

const LOOKBACKS = [
  { value: 4, label: "4h" },
  { value: 24, label: "24h" },
  { value: 168, label: "7d" },
];

// League chips apply to every tab; the lookback narrows trending activity only.
function MarketControls({
  state,
}: {
  state: ReturnType<typeof useMarketState>;
}) {
  const trending = state.tab !== "waiverRanks";
  return (
    <>
      <div className="mt-3 flex flex-wrap items-center justify-between gap-2 md:justify-start md:gap-4">
        <LeagueChips
          leagues={labelLeagues(state.leagues)}
          selected={state.selected}
          onSelect={state.setSelected}
        />
        {trending && (
          <SegmentedControl
            label="Lookback"
            options={LOOKBACKS}
            value={state.hours}
            onChange={state.setHours}
          />
        )}
      </div>
      {!trending && (
        <div className="my-2.5">
          <SegmentedControl
            label="Expert panel"
            options={EXPERT_PANELS}
            value={state.panel}
            onChange={state.choosePanel}
          />
        </div>
      )}
    </>
  );
}

export default function TrendingPlayersPage() {
  const state = useMarketState();
  const { tab } = state;
  return (
    <div className="mx-auto max-w-[1140px] pb-12">
      <h1 className="type-title">Market</h1>
      <MarketTabs value={tab} onChange={state.setTabForgettingPanel} />
      {tab === "waiverRanks" ? (
        // The right-hand space on a wide screen is for the chosen player's details.
        <div className="lg:pr-[400px]">
          <MarketControls state={state} />
          <WaiverRanksView
            key={state.panel}
            panel={state.panel}
            selected={state.selected}
            onPanel={state.choosePanel}
            onRising={() => state.setTabForgettingPanel("add")}
          />
        </div>
      ) : (
        <div className="max-w-[788px]">
          <MarketControls state={state} />
          <TrendingView
            key={tab}
            direction={tab}
            hours={state.hours}
            selected={state.selected}
          />
        </div>
      )}
    </div>
  );
}
