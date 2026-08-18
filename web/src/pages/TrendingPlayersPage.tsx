import { useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { AlertTriangle, Search } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Card } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { useTrendingPlayers } from "@/queries/trending";
import type { OwnershipSummary, TrendingPlayer, TrendingSection } from "@/types/dtos";

const lookbacks = [
  { value: 4, label: "4 hours" },
  { value: 24, label: "24 hours" },
  { value: 168, label: "7 days" },
];

export default function TrendingPlayersPage() {
  const [lookbackHours, setLookbackHours] = useState(24);
  const [query, setQuery] = useState("");
  const [position, setPosition] = useState("all");
  const trending = useTrendingPlayers(lookbackHours);

  const positions = useMemo(() => {
    const all = [...(trending.data?.adds.items ?? []), ...(trending.data?.drops.items ?? [])];
    return [...new Set(all.map(({ player }) => player.position))].sort();
  }, [trending.data]);

  const filter = (section: TrendingSection) =>
    section.items.filter(({ player }: TrendingPlayer) => {
      const matchesName = player.fullName.toLowerCase().includes(query.toLowerCase());
      const matchesPosition = position === "all" || player.position === position;
      return matchesName && matchesPosition;
    });

  return (
    <div className="space-y-6 pb-12">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <div className="mb-2 flex items-center gap-2">
            <Badge variant="outline">Sleeper trending</Badge>
            <span className="text-xs text-muted-foreground">Adds and Drops are separate signals</span>
          </div>
          <h1 className="text-3xl font-bold tracking-tight">Trending players</h1>
          <p className="mt-1 text-sm text-muted-foreground">
            Explore the most active players across the configured market signal.
          </p>
        </div>
        <label className="text-sm">
          <span className="mb-1 block text-xs font-medium text-muted-foreground">Lookback</span>
          <select
            className="h-9 rounded-md border border-input bg-background px-3 text-sm"
            value={lookbackHours}
            onChange={(event) => setLookbackHours(Number(event.target.value))}
          >
            {lookbacks.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
          </select>
        </label>
      </div>

      <div className="flex flex-wrap gap-3 rounded-lg border bg-card p-3">
        <div className="relative min-w-64 flex-1">
          <Search className="absolute left-3 top-2.5 h-4 w-4 text-muted-foreground" />
          <Input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Find a player..." className="pl-9" />
        </div>
        <select
          className="h-9 rounded-md border border-input bg-background px-3 text-sm"
          value={position}
          onChange={(event) => setPosition(event.target.value)}
        >
          <option value="all">All positions</option>
          {positions.map((item) => <option key={item} value={item}>{item}</option>)}
        </select>
      </div>

      {trending.isPending && <p className="text-sm text-muted-foreground">Loading trending activity...</p>}
      {trending.isError && <p className="rounded-md border border-destructive/50 p-4 text-sm text-destructive">Could not load trending activity.</p>}
      {trending.data && (
        <div className="grid gap-4 lg:grid-cols-2">
          <SignalColumn section={trending.data.adds} items={filter(trending.data.adds)} />
          <SignalColumn section={trending.data.drops} items={filter(trending.data.drops)} />
        </div>
      )}
    </div>
  );
}

function SignalColumn({ section, items }: { section: TrendingSection; items: TrendingPlayer[] }) {
  const isAdd = section.activityType === "add";
  return (
    <section className="rounded-xl border p-4">
      <div className="mb-3 flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Badge className={isAdd ? "bg-emerald-600 hover:bg-emerald-600" : "bg-rose-600 hover:bg-rose-600"}>{isAdd ? "ADD" : "DROP"}</Badge>
          <h2 className="font-semibold">{isAdd ? "Available targets" : "Roster watch"}</h2>
        </div>
        <div className="text-right text-xs text-muted-foreground">
          <div>{items.length} shown</div>
          <div>{freshnessLabel(section.fetchedAtUtc)}</div>
        </div>
      </div>
      {section.isUnavailable && <StatusMessage message={section.message ?? "Signal unavailable."} />}
      {section.isStale && <StatusMessage message={section.message ?? "Showing stale data."} stale />}
      <div className="space-y-2">
        {items.map(({ player, activityCount, ownership }) => (
          <Card key={player.playerId} className="p-3">
            <div className="flex items-start justify-between gap-3">
              <div>
                <Link to={`/player?playerId=${encodeURIComponent(player.playerId)}`} className="font-semibold hover:underline">{player.fullName}</Link>
                <div className="mt-1 flex items-center gap-2 text-xs text-muted-foreground">
                  <Badge variant="outline">{player.position}</Badge>
                  <span>{player.nflTeam || "—"}</span>
                </div>
              </div>
              <span className="font-semibold">{activityCount}</span>
            </div>
            <OwnershipRow ownership={ownership} />
          </Card>
        ))}
      </div>
      {section.isPartial && <p className="mt-3 text-xs text-muted-foreground">{section.omittedCount} result(s) omitted because canonical details were unavailable.</p>}
    </section>
  );
}

const availabilityStyles: Record<
  OwnershipSummary["availability"],
  { label: string; className: string }
> = {
  available: { label: "Available", className: "border-emerald-500/50 text-emerald-700 dark:text-emerald-300" },
  availableInSome: { label: "Available in some", className: "border-amber-500/50 text-amber-700 dark:text-amber-300" },
  owned: { label: "Owned", className: "border-muted text-muted-foreground" },
  unknown: { label: "Unknown", className: "border-muted text-muted-foreground" },
};

function ownershipTooltip(ownership: OwnershipSummary | null): string | undefined {
  if (!ownership) return undefined;
  if (ownership.availability === "owned" || ownership.availability === "availableInSome") {
    const free = ownership.availableIn.map((l) => l.leagueName);
    const rostered = ownership.ownedIn.map((l) =>
      l.teamName ? `${l.leagueName} (${l.teamName})` : l.leagueName
    );
    const parts: string[] = [];
    if (free.length) parts.push(`Free in: ${free.join(", ")}`);
    if (rostered.length) parts.push(`Rostered in: ${rostered.join(", ")}`);
    return parts.join("\n") || undefined;
  }
  return undefined;
}

function OwnershipRow({ ownership }: { ownership: OwnershipSummary | null }) {
  // A null summary means enrichment did not attach ownership for this player — treat as Unknown.
  const availability = ownership?.availability ?? "unknown";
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
        <span>
          {ownership!.ownedLeagues}/{ownership!.checkedLeagues} leagues
        </span>
      )}
      {ownership && ownership.unavailableLeagues > 0 && (
        <span className="inline-flex items-center gap-1 text-amber-700 dark:text-amber-300">
          <AlertTriangle className="h-3 w-3" />
          {ownership.unavailableLeagues} unavailable
        </span>
      )}
      {ownership?.asOfUtc && <span>· ownership {freshnessLabel(ownership.asOfUtc).toLowerCase()}</span>}
    </div>
  );
}

function freshnessLabel(fetchedAtUtc: string | null) {
  if (!fetchedAtUtc) return "Freshness unavailable";
  const ageMinutes = Math.max(0, Math.floor((Date.now() - Date.parse(fetchedAtUtc)) / 60_000));
  if (ageMinutes < 1) return "Updated just now";
  if (ageMinutes < 60) return `Updated ${ageMinutes}m ago`;
  const ageHours = Math.floor(ageMinutes / 60);
  return `Updated ${ageHours}h ago`;
}

function StatusMessage({ message, stale = false }: { message: string; stale?: boolean }) {
  return <div className={`mb-3 flex items-center gap-2 rounded-md border p-2 text-xs ${stale ? "border-amber-500/50 text-amber-700 dark:text-amber-300" : "border-muted text-muted-foreground"}`}><AlertTriangle className="h-3.5 w-3.5" />{message}</div>;
}
