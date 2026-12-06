import { AlertTriangle } from "lucide-react";
import { Skeleton } from "@/components/ui/skeleton";
import { FallingPanel } from "@/features/market/FallingPanel";
import { LeagueChips } from "@/features/market/LeagueChips";
import { MarketFilters } from "@/features/market/MarketFilters";
import { MarketList } from "@/features/market/MarketList";
import { RisingView } from "@/features/market/RisingView";
import { SegmentedControl } from "@/features/market/SegmentedControl";
import { SignalNotices } from "@/features/market/SignalNotices";
import {
  applyFilter,
  lookbackLabel,
  type MarketFilter,
} from "@/features/market/filters";
import type { MarketKind } from "@/features/market/MarketRow";
import { useMarketState } from "@/features/market/useMarketState";
import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";
import type { ConfiguredLeague, TrendingPlayers } from "@/types/dtos";

const TABS = [
  { value: "add", label: "Rising" },
  { value: "drop", label: "Falling" },
] satisfies { value: MarketKind; label: string }[];
const LOOKBACKS = [
  { value: 4, label: "4h" },
  { value: 24, label: "24h" },
  { value: 168, label: "7d" },
];

function LoadingState() {
  return (
    <div role="status" aria-live="polite" className="mt-6 space-y-2">
      <span className="sr-only">Loading the market…</span>
      {[0, 1, 2, 3].map((i) => (
        <Skeleton key={i} className="h-14 w-full rounded-lg" />
      ))}
    </div>
  );
}

function ErrorState() {
  return (
    <p
      role="alert"
      className="mt-6 flex items-center gap-2 rounded-md border border-destructive/50 bg-destructive/10 p-4 text-sm text-destructive"
    >
      <AlertTriangle className="h-4 w-4" />
      Could not load the market. Please try again.
    </p>
  );
}

function MarketBody({
  data,
  tab,
  filter,
  league,
  meta,
  viewingAs,
}: {
  data: TrendingPlayers;
  tab: MarketKind;
  filter: MarketFilter;
  league: ConfiguredLeague | null;
  meta: LeagueMetaMap;
  viewingAs: ViewingAsTeams;
}) {
  const section = tab === "add" ? data.adds : data.drops;
  const items = applyFilter(section.items, filter);
  return (
    <>
      <SignalNotices section={section} />
      {tab === "add" ? (
        <RisingView
          adds={items}
          meta={meta}
          viewingAs={viewingAs}
          league={league}
        />
      ) : league ? (
        <FallingPanel
          league={league}
          drops={items}
          meta={meta}
          viewingAs={viewingAs}
        />
      ) : (
        <MarketList
          title="Being dropped"
          hint="Trending drops across Sleeper. Choose a league to see your own."
          items={items}
          kind="drop"
          meta={meta}
          viewingAs={viewingAs}
          empty="No trending drops match."
        />
      )}
    </>
  );
}

function MarketResults({
  state,
}: {
  state: ReturnType<typeof useMarketState>;
}) {
  const { trending, tab, filter, league, meta, leagues } = state;
  const { teams } = useViewingAsTeams(leagues);
  if (trending.isPending) return <LoadingState />;
  if (trending.isError) return <ErrorState />;
  return (
    <MarketBody
      data={trending.data}
      tab={tab}
      filter={filter}
      league={league}
      meta={meta}
      viewingAs={teams}
    />
  );
}

function MarketControls({
  state,
}: {
  state: ReturnType<typeof useMarketState>;
}) {
  return (
    <>
      <LeagueChips
        leagues={state.leagues}
        meta={state.meta}
        selected={state.selected}
        onSelect={state.setSelected}
      />
      <div className="mt-5 flex items-center justify-between gap-3">
        <SegmentedControl
          label="Direction"
          options={TABS}
          value={state.tab}
          onChange={state.setTab}
        />
        <SegmentedControl
          label="Lookback"
          options={LOOKBACKS}
          value={state.hours}
          onChange={state.setHours}
        />
      </div>
      <MarketFilters
        filter={state.filter}
        positions={state.positions}
        onChange={state.setFilter}
      />
    </>
  );
}

export default function TrendingPlayersPage() {
  const state = useMarketState();
  return (
    <div className="mx-auto max-w-3xl pb-12">
      <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
        Market
      </h1>
      <p className="mt-1 text-sm text-muted-foreground">
        What the Sleeper crowd is adding and dropping, seen through your
        leagues.
      </p>
      <p className="mt-1 text-xs text-muted-foreground">
        Trending covers only the top 25 players by activity over the last{" "}
        {lookbackLabel(state.hours)}, not every player.
      </p>
      <MarketControls state={state} />
      <MarketResults state={state} />
    </div>
  );
}
