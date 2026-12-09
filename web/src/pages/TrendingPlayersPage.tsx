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
  WaiverRanksSubtitle,
  WaiverRanksView,
} from "@/features/market/WaiverRanksView";
import {
  applyFilter,
  lookbackLabel,
  type MarketFilter,
} from "@/features/market/filters";
import type { MarketKind } from "@/features/market/MarketRow";
import {
  useMarketState,
  type MarketView,
} from "@/features/market/useMarketState";
import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import type { MarketLens } from "@/features/market/marketLens";
import type { ConfiguredLeague, TrendingPlayers } from "@/types/dtos";

const TABS = [
  { value: "add", label: "Rising" },
  { value: "drop", label: "Falling" },
  { value: "waiverRanks", label: "Waiver ranks" },
] satisfies { value: MarketView; label: string }[];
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
          hint="Trending drops across Sleeper. Choose a league to see your own."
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
  if (trending.isPending) return <LoadingState />;
  if (trending.isError) return <ErrorState />;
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

// The league chips, lookback and filters narrow trending activity only.
function MarketControls({
  state,
}: {
  state: ReturnType<typeof useMarketState>;
}) {
  const trending = state.tab !== "waiverRanks";
  return (
    <>
      {trending && (
        <LeagueChips
          leagues={state.leagues}
          meta={state.meta}
          selected={state.selected}
          onSelect={state.setSelected}
        />
      )}
      <div className="mt-5 flex flex-wrap items-center justify-between gap-3">
        <SegmentedControl
          label="View"
          options={TABS}
          value={state.tab}
          onChange={state.setTab}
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
      {trending && (
        <MarketFilters
          filter={state.filter}
          positions={state.positions}
          onChange={state.setFilter}
        />
      )}
    </>
  );
}

function TrendingSubtitle({ hours }: { hours: number }) {
  return (
    <>
      <p className="mt-1 text-sm text-muted-foreground">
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
    <div className="mx-auto max-w-3xl pb-12">
      <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
        Market
      </h1>
      {tab === "waiverRanks" ? (
        <WaiverRanksSubtitle />
      ) : (
        <TrendingSubtitle hours={state.hours} />
      )}
      <MarketControls state={state} />
      {tab === "waiverRanks" ? (
        <WaiverRanksView />
      ) : (
        <MarketResults state={state} tab={tab} />
      )}
    </div>
  );
}
