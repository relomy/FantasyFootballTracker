import { ExpertPanelPicker } from "@/features/market/ExpertPanelPicker";
import ThemeToggle from "@/components/ThemeToggle";
import { FallingPanel } from "@/features/market/FallingPanel";
import { LeagueChips } from "@/features/market/LeagueChips";
import { ErrorState, LoadingState } from "@/features/market/LoadStates";
import { MarketFilters } from "@/features/market/MarketFilters";
import { MarketList } from "@/features/market/MarketList";
import { MarketTabs } from "@/features/market/MarketTabs";
import { RisingView } from "@/features/market/RisingView";
import { SegmentedControl } from "@/features/market/SegmentedControl";
import { SignalNotices } from "@/features/market/SignalNotices";
import { WaiverRanksView } from "@/features/market/WaiverRanksView";
import {
  applyFilter,
  lookbackLabel,
  type MarketFilter,
} from "@/features/market/filters";
import type { MarketKind } from "@/features/market/MarketRow";
import { useMarketState } from "@/features/market/useMarketState";
import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import type { MarketLens } from "@/features/market/marketLens";
import type { ConfiguredLeague, TrendingPlayers } from "@/types/dtos";

const LOOKBACKS = [
  { value: 4, label: "4h" },
  { value: 24, label: "24h" },
  { value: 168, label: "7d" },
];

function MarketBody({
  data,
  tab,
  filter,
  league,
  lens,
}: {
  data: TrendingPlayers;
  tab: MarketKind;
  filter: MarketFilter;
  league: ConfiguredLeague | null;
  lens: MarketLens;
}) {
  const section = tab === "add" ? data.adds : data.drops;
  const items = applyFilter(section.items, filter);
  return (
    <>
      <SignalNotices section={section} />
      {tab === "add" ? (
        <RisingView adds={items} lens={lens} league={league} />
      ) : league ? (
        <FallingPanel league={league} drops={items} lens={lens} />
      ) : (
        <MarketList
          title="Being dropped"
          hint="Trending drops across Sleeper. Choose a league to see which are on your roster."
          items={items}
          kind="drop"
          lens={lens}
          empty="No trending drops match."
        />
      )}
    </>
  );
}

function MarketResults({
  state,
  tab,
}: {
  state: ReturnType<typeof useMarketState>;
  tab: MarketKind;
}) {
  const { trending, filter, league, meta, leagues } = state;
  const { teams } = useViewingAsTeams(leagues);
  if (trending.isPending) return <LoadingState label="Loading the market…" />;
  if (trending.isError)
    return (
      <ErrorState message="Could not load the market. Please try again." />
    );
  return (
    <MarketBody
      data={trending.data}
      tab={tab}
      filter={filter}
      league={league}
      lens={{ meta, viewingAs: teams }}
    />
  );
}

// League chips apply to every tab; the lookback and filters narrow trending activity only.
function MarketControls({
  state,
}: {
  state: ReturnType<typeof useMarketState>;
}) {
  const trending = state.tab !== "waiverRanks";
  return (
    <>
      <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
        <LeagueChips
          leagues={state.leagues}
          meta={state.meta}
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
      {trending ? (
        <MarketFilters
          filter={state.filter}
          positions={state.positions}
          onChange={state.setFilter}
        />
      ) : (
        <ExpertPanelPicker value={state.panel} onChange={state.choosePanel} />
      )}
    </>
  );
}

function TrendingSubtitle({ hours }: { hours: number }) {
  return (
    <>
      <p className="mt-3 text-sm text-muted-foreground">
        What the Sleeper crowd is adding and dropping, seen through your
        leagues.
      </p>
      <p className="mt-1 text-xs text-muted-foreground">
        Trending covers only the top 25 players by activity over the last{" "}
        {lookbackLabel(hours)}, not every player.
      </p>
    </>
  );
}

export default function TrendingPlayersPage() {
  const state = useMarketState();
  const { tab } = state;
  return (
    <div className="mx-auto max-w-[1140px] pb-12">
      <div className="flex items-center justify-between gap-3">
        <h1 className="type-title">Market</h1>
        {/* Phones have no theme menu in the bar; it sits here until Home takes it. */}
        <ThemeToggle className="md:hidden" />
      </div>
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
        <div className="max-w-3xl">
          <TrendingSubtitle hours={state.hours} />
          <MarketControls state={state} />
          <MarketResults state={state} tab={tab} />
        </div>
      )}
    </div>
  );
}
