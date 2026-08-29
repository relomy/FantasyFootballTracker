import { useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { AlertTriangle, Search } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Card } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { useTrendingPlayers } from "@/queries/trending";
import type {
  OwnershipAvailability,
  OwnershipSummary,
  TrendingPlayer,
  TrendingSection,
} from "@/types/dtos";

const lookbacks = [
  { value: 4, label: "4 hours" },
  { value: 24, label: "24 hours" },
  { value: 168, label: "7 days" },
];

// A null summary means enrichment did not attach ownership for this player, which
// the glossary treats as Unknown. Kept in one place so the filter and the badge agree.
const resolveAvailability = (
  ownership: OwnershipSummary | null,
): OwnershipAvailability => ownership?.availability ?? "unknown";

const availabilityFilters: {
  value: OwnershipAvailability | "all";
  label: string;
}[] = [
  { value: "all", label: "All availability" },
  { value: "available", label: "Available" },
  { value: "availableInSome", label: "Available in some" },
  { value: "owned", label: "Owned" },
  { value: "unknown", label: "Unknown" },
];

export default function TrendingPlayersPage() {
  const [lookbackHours, setLookbackHours] = useState(24);
  const [query, setQuery] = useState("");
  const [position, setPosition] = useState("all");
  const [availability, setAvailability] = useState<
    OwnershipAvailability | "all"
  >("all");
  const trending = useTrendingPlayers(lookbackHours);

  const positions = useMemo(() => {
    const all = [
      ...(trending.data?.adds.items ?? []),
      ...(trending.data?.drops.items ?? []),
    ];
    return [...new Set(all.map(({ player }) => player.position))].sort();
  }, [trending.data]);

  const filter = (section: TrendingSection) =>
    section.items.filter(({ player, ownership }: TrendingPlayer) => {
      const matchesName = player.fullName
        .toLowerCase()
        .includes(query.toLowerCase());
      const matchesPosition =
        position === "all" || player.position === position;
      const matchesAvailability =
        availability === "all" ||
        resolveAvailability(ownership) === availability;
      return matchesName && matchesPosition && matchesAvailability;
    });

  return (
    <div className="space-y-6 pb-12">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <div className="mb-2 flex items-center gap-2">
            <Badge variant="outline">Sleeper trending</Badge>
            <span className="text-xs text-muted-foreground">
              Adds and Drops are separate signals
            </span>
          </div>
          <h1 className="text-3xl font-bold tracking-tight">
            Trending players
          </h1>
          <p className="mt-1 text-sm text-muted-foreground">
            Explore the most active players across the configured market signal.
          </p>
        </div>
        <div className="flex flex-col gap-1">
          <Label
            htmlFor="lookback"
            className="text-xs font-medium text-muted-foreground"
          >
            Lookback
          </Label>
          <Select
            value={String(lookbackHours)}
            onValueChange={(value) => setLookbackHours(Number(value))}
          >
            <SelectTrigger id="lookback" className="w-[160px]">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {lookbacks.map((option) => (
                <SelectItem key={option.value} value={String(option.value)}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      </div>

      <div className="flex flex-wrap items-end gap-3 rounded-lg border border-border bg-card p-3">
        <div className="min-w-64 flex-1">
          <Label
            htmlFor="player-search"
            className="mb-1 block text-xs font-medium text-muted-foreground"
          >
            Search
          </Label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-muted-foreground" />
            <Input
              id="player-search"
              value={query}
              onChange={(event) => setQuery(event.target.value)}
              placeholder="Find a player..."
              aria-label="Find a player"
              className="pl-9"
            />
          </div>
        </div>
        <div className="flex flex-col gap-1">
          <Label
            htmlFor="position"
            className="text-xs font-medium text-muted-foreground"
          >
            Position
          </Label>
          <Select value={position} onValueChange={setPosition}>
            <SelectTrigger id="position" className="w-[160px]">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">All positions</SelectItem>
              {positions.map((item) => (
                <SelectItem key={item} value={item}>
                  {item}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="flex flex-col gap-1">
          <Label
            htmlFor="availability"
            className="text-xs font-medium text-muted-foreground"
          >
            Availability
          </Label>
          <Select
            value={availability}
            onValueChange={(value) =>
              setAvailability(value as OwnershipAvailability | "all")
            }
          >
            <SelectTrigger id="availability" className="w-[180px]">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {availabilityFilters.map((option) => (
                <SelectItem key={option.value} value={option.value}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      </div>

      {trending.isPending && <LoadingState />}
      {trending.isError && (
        <p
          role="alert"
          className="flex items-center gap-2 rounded-md border border-destructive/50 bg-destructive/10 p-4 text-sm text-destructive"
        >
          <AlertTriangle className="h-4 w-4" />
          Could not load trending activity. Please try again.
        </p>
      )}
      {trending.data && (
        <div className="grid gap-4 lg:grid-cols-2">
          <SignalColumn
            section={trending.data.adds}
            items={filter(trending.data.adds)}
          />
          <SignalColumn
            section={trending.data.drops}
            items={filter(trending.data.drops)}
          />
        </div>
      )}
    </div>
  );
}

function LoadingState() {
  return (
    <div role="status" aria-live="polite" className="grid gap-4 lg:grid-cols-2">
      <span className="sr-only">Loading trending activity…</span>
      {[0, 1].map((column) => (
        <section key={column} className="rounded-xl border border-border p-4">
          <Skeleton className="mb-3 h-6 w-40" />
          <div className="space-y-2">
            {[0, 1, 2].map((row) => (
              <Skeleton key={row} className="h-20 w-full rounded-lg" />
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}

function SignalColumn({
  section,
  items,
}: {
  section: TrendingSection;
  items: TrendingPlayer[];
}) {
  const isAdd = section.activityType === "add";
  const label = isAdd ? "Adds" : "Drops";
  return (
    <section aria-label={label} className="rounded-xl border border-border p-4">
      <div className="mb-3 flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Badge
            className={
              isAdd
                ? "bg-positive text-positive-foreground hover:bg-positive"
                : "bg-negative text-negative-foreground hover:bg-negative"
            }
          >
            {isAdd ? "ADD" : "DROP"}
          </Badge>
          <h2 className="font-semibold">
            {isAdd ? "Available targets" : "Roster watch"}
          </h2>
        </div>
        <div className="text-right text-xs text-muted-foreground">
          <div>{items.length} shown</div>
          <div>{freshnessLabel(section.fetchedAtUtc)}</div>
        </div>
      </div>
      {section.isUnavailable && (
        <StatusMessage message={section.message ?? "Signal unavailable."} />
      )}
      {section.isStale && (
        <StatusMessage
          message={section.message ?? "Showing stale data."}
          stale
        />
      )}
      {items.length === 0 && !section.isUnavailable ? (
        <p className="rounded-lg border border-dashed border-border p-6 text-center text-sm text-muted-foreground">
          No trending {isAdd ? "adds" : "drops"} match your filters.
        </p>
      ) : (
        <div className="space-y-2">
          {items.map(({ player, activityCount, ownership }) => (
            <Card key={player.playerId} className="p-3">
              <div className="flex items-start justify-between gap-3">
                <div>
                  <Link
                    to={`/player?playerId=${encodeURIComponent(player.playerId)}`}
                    className="font-semibold hover:text-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-card"
                  >
                    {player.fullName}
                  </Link>
                  <div className="mt-1 flex items-center gap-2 text-xs text-muted-foreground">
                    <Badge variant="outline">{player.position}</Badge>
                    <span>{player.nflTeam || "—"}</span>
                  </div>
                </div>
                <span className="font-semibold tabular-nums">
                  {activityCount}
                </span>
              </div>
              <OwnershipRow ownership={ownership} />
            </Card>
          ))}
        </div>
      )}
      {section.isPartial && (
        <p className="mt-3 text-xs text-muted-foreground">
          {section.omittedCount} result(s) omitted because canonical details
          were unavailable.
        </p>
      )}
    </section>
  );
}

const availabilityStyles: Record<
  OwnershipSummary["availability"],
  { label: string; className: string }
> = {
  available: {
    label: "Available",
    className: "border-positive/50 text-positive",
  },
  availableInSome: {
    label: "Available in some",
    className: "border-attention/50 text-attention",
  },
  owned: { label: "Owned", className: "border-border text-muted-foreground" },
  unknown: {
    label: "Unknown",
    className: "border-border text-muted-foreground",
  },
};

function ownershipTooltip(
  ownership: OwnershipSummary | null,
): string | undefined {
  if (!ownership) return undefined;
  if (
    ownership.availability === "owned" ||
    ownership.availability === "availableInSome"
  ) {
    const free = ownership.availableIn.map((l) => l.leagueName);
    const rostered = ownership.ownedIn.map((l) =>
      l.teamName ? `${l.leagueName} (${l.teamName})` : l.leagueName,
    );
    const parts: string[] = [];
    if (free.length) parts.push(`Free in: ${free.join(", ")}`);
    if (rostered.length) parts.push(`Rostered in: ${rostered.join(", ")}`);
    return parts.join("\n") || undefined;
  }
  return undefined;
}

function OwnershipRow({ ownership }: { ownership: OwnershipSummary | null }) {
  const availability = resolveAvailability(ownership);
  const style = availabilityStyles[availability];
  const showCounts = ownership !== null && availability !== "unknown";
  const tooltip = ownershipTooltip(ownership);

  return (
    <div className="mt-2 flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
      <Badge
        variant="outline"
        className={`${style.className}${tooltip ? " cursor-help" : ""}`}
        title={tooltip}
      >
        {style.label}
      </Badge>
      {showCounts && (
        <span className="tabular-nums">
          {ownership!.ownedLeagues}/{ownership!.checkedLeagues} leagues
        </span>
      )}
      {ownership && ownership.unavailableLeagues > 0 && (
        <span className="inline-flex items-center gap-1 text-attention">
          <AlertTriangle className="h-3 w-3" />
          {ownership.unavailableLeagues} unavailable
        </span>
      )}
      {ownership?.asOfUtc && (
        <span>
          · ownership {freshnessLabel(ownership.asOfUtc).toLowerCase()}
        </span>
      )}
    </div>
  );
}

function freshnessLabel(fetchedAtUtc: string | null) {
  if (!fetchedAtUtc) return "Freshness unavailable";
  const ageMinutes = Math.max(
    0,
    Math.floor((Date.now() - Date.parse(fetchedAtUtc)) / 60_000),
  );
  if (ageMinutes < 1) return "Updated just now";
  if (ageMinutes < 60) return `Updated ${ageMinutes}m ago`;
  const ageHours = Math.floor(ageMinutes / 60);
  return `Updated ${ageHours}h ago`;
}

function StatusMessage({
  message,
  stale = false,
}: {
  message: string;
  stale?: boolean;
}) {
  return (
    <div
      className={`mb-3 flex items-center gap-2 rounded-md border p-2 text-xs ${
        stale
          ? "border-attention/50 text-attention"
          : "border-border text-muted-foreground"
      }`}
    >
      <AlertTriangle className="h-3.5 w-3.5" />
      {message}
    </div>
  );
}
