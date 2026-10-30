import { useMemo, useState } from "react";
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
  NO_POSITION,
  applyFilter,
  lookbackLabel,
  positionsOf,
  type MarketFilter,
} from "@/features/market/filters";
import { buildLeagueMeta, leagueKey } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useTrendingPlayers } from "@/queries/trending";
import type { ConfiguredLeague, TrendingPlayers } from "@/types/dtos";

type Tab = "adds" | "drops";

const TABS = [
  { value: "adds" as Tab, label: "Rising" },
  { value: "drops" as Tab, label: "Falling" },
];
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
}: {
  data: TrendingPlayers;
  tab: Tab;
  filter: MarketFilter;
  league: ConfiguredLeague | null;
  meta: ReturnType<typeof buildLeagueMeta>;
}) {
  const section = tab === "adds" ? data.adds : data.drops;
  const items = applyFilter(section.items, filter);
  return (
    <>
      <SignalNotices section={section} />
      {tab === "adds" ? (
        <RisingView
          adds={items}
          meta={meta}
          leagueId={league?.leagueId}
          leagueName={league?.name}
        />
      ) : league ? (
        <FallingPanel league={league} drops={items} meta={meta} />
      ) : (
        <MarketList
          title="Being dropped"
          hint="Trending drops across Sleeper. Choose a league to see your own."
          items={items}
          kind="drop"
          meta={meta}
          empty="No trending drops match."
        />
      )}
    </>
  );
}

export default function TrendingPlayersPage() {
  const [hours, setHours] = useState(24);
  const [tab, setTab] = useState<Tab>("adds");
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
        {lookbackLabel(hours)}, not every player.
      </p>
      <LeagueChips
        leagues={leagues}
        meta={meta}
        selected={selected}
        onSelect={setSelected}
      />
      <div className="mt-5 flex items-center justify-between gap-3">
        <SegmentedControl
          label="Direction"
          options={TABS}
          value={tab}
          onChange={setTab}
        />
        <SegmentedControl
          label="Lookback"
          options={LOOKBACKS}
          value={hours}
          onChange={setHours}
        />
      </div>
      <MarketFilters
        filter={filter}
        positions={positions}
        onChange={setFilter}
      />
      {trending.isPending && <LoadingState />}
      {trending.isError && <ErrorState />}
      {trending.data && (
        <MarketBody
          data={trending.data}
          tab={tab}
          filter={filter}
          league={league}
          meta={meta}
        />
      )}
    </div>
  );
}
