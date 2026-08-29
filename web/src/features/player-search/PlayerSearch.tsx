import { useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { useDebounce } from "use-debounce";
import {
  Command,
  CommandEmpty,
  CommandGroup,
  CommandInput,
  CommandItem,
  CommandList,
} from "@/components/ui/command";
import { Card } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { toast } from "sonner";
import {
  usePlayerSuggest,
  useGetOwnership,
  useGetPlayer,
} from "@/queries/playerSearch";
import { PlayerOwnership } from "@/types/dtos";
import PlayerCard from "./PlayerCard";

const LastSelectedKey = "fft:lastSelectedPlayerId";
const RecentPlayersKey = "fft:recentPlayers";
type RecentItem = {
  playerId: string;
  fullName: string;
  position?: string;
  nflTeam?: string;
  ts: number;
};
const MAX_RECENTS = 5;

export default function PlayerSearch() {
  const [searchParams, setSearchParams] = useSearchParams();
  const urlPlayerId = searchParams.get("playerId");
  const [query, setQuery] = useState("");
  const [debouncedQuery] = useDebounce(query, 300);
  // URL wins over the last-viewed fallback so deep links resolve on first render.
  const [selectedId, setSelectedId] = useState<string | null>(
    () => urlPlayerId ?? localStorage.getItem(LastSelectedKey),
  );
  const [recents, setRecents] = useState<RecentItem[]>([]);

  // The URL is the source of truth for the selected player, so deep links and the
  // "open player" link from a trending result load that player, not the last one viewed.
  function selectPlayer(playerId: string) {
    setSelectedId(playerId);
    localStorage.setItem(LastSelectedKey, playerId);
    setSearchParams(
      (prev) => {
        prev.set("playerId", playerId);
        return prev;
      },
      { replace: true },
    );
  }

  const showRecents = recents.length > 0 && query.trim().length === 0;

  // Identity fallback so the card never renders empty on re-open/id-only or on
  // a failed detail fetch: reuse the recents entry for the selected player.
  const recentForSelected = recents.find((r) => r.playerId === selectedId);
  const selectedFallback = recentForSelected
    ? {
        fullName: recentForSelected.fullName,
        position: recentForSelected.position,
        nflTeam: recentForSelected.nflTeam,
      }
    : null;

  const {
    data: suggestions,
    isFetching: loadingSuggest,
    error: suggestError,
  } = usePlayerSuggest(debouncedQuery, true);

  const {
    data: ownership,
    isFetching: loadingOwnership,
    error: ownershipError,
  } = useGetOwnership(selectedId ?? "", !!selectedId);

  const {
    data: playerDetail,
    isFetching: loadingDetail,
    error: detailError,
  } = useGetPlayer(selectedId ?? "", !!selectedId);

  useEffect(() => {
    if (suggestError) toast.error("Failed to search players");
  }, [suggestError]);

  useEffect(() => {
    if (detailError) toast.error("Failed to load player detail");
  }, [detailError]);

  useEffect(() => {
    if (ownershipError) {
      toast.error("Failed to load ownership");
      return;
    }
    if (!loadingOwnership && ownership) {
      const owned = ownership.ownerships.filter((o) => o.teamId).length;
      const total = ownership.ownerships.length;
      toast.success(
        `${ownership.fullName}: owned in ${owned}/${total} leagues`,
        { duration: 2500 },
      );
    }
  }, [ownership, loadingOwnership, ownershipError]);

  // Follow later URL changes (back/forward, or clicking another trending link while mounted).
  useEffect(() => {
    if (urlPlayerId) setSelectedId(urlPlayerId);
  }, [urlPlayerId]);

  useEffect(() => {
    const raw = localStorage.getItem(RecentPlayersKey);
    if (raw) {
      try {
        const parsed = JSON.parse(raw) as RecentItem[];
        setRecents(parsed);
      } catch {
        // ignore bad JSON
      }
    }
  }, []);

  function saveRecent(item: RecentItem) {
    setRecents((prev) => {
      const deduped = [
        item,
        ...prev.filter((x) => x.playerId !== item.playerId),
      ].slice(0, MAX_RECENTS);
      localStorage.setItem(RecentPlayersKey, JSON.stringify(deduped));
      return deduped;
    });
  }

  function clearRecents() {
    localStorage.removeItem(RecentPlayersKey);
    setRecents([]);
  }

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">Player Search</h2>

      <Card className="p-0 overflow-hidden">
        <Command shouldFilter={false}>
          <div className="px-3 pt-3">
            <CommandInput
              placeholder="Search player by name…"
              value={query}
              onValueChange={setQuery}
            />
          </div>
          <CommandList className="max-h-72">
            {loadingSuggest && (
              <div className="p-3 space-y-2">
                <div className="h-6 w-2/3 animate-pulse rounded bg-zinc-200 dark:bg-zinc-800" />
                <div className="h-6 w-1/2 animate-pulse rounded bg-zinc-200 dark:bg-zinc-800" />
                <div className="h-6 w-3/4 animate-pulse rounded bg-zinc-200 dark:bg-zinc-800" />
              </div>
            )}
            <CommandEmpty>No results</CommandEmpty>
            {showRecents && (
              <>
                <div className="flex items-center justify-between px-3 pt-2 pb-1">
                  <div className="text-[11px] uppercase tracking-wide opacity-70">
                    Recent
                  </div>
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-7 px-2 text-xs"
                    onClick={clearRecents}
                    aria-label="Clear recent searches"
                  >
                    Clear
                  </Button>
                </div>
                <CommandGroup>
                  {recents.slice(0, MAX_RECENTS).map((r) => (
                    <CommandItem
                      key={`recent-${r.playerId}`}
                      className="
                        hover:bg-emerald-500/15
                        [&[aria-selected=true]]:bg-transparent [&[aria-selected=true]]:text-inherit
                      "
                      value={r.fullName}
                      onSelect={() => {
                        setQuery(r.fullName);
                        selectPlayer(r.playerId);
                      }}
                    >
                      <div className="flex w-full items-center justify-between gap-4">
                        <div className="font-medium text-sm opacity-90">
                          {r.fullName}
                        </div>
                        <div className="flex items-center gap-2">
                          {r.position && (
                            <Badge
                              variant="secondary"
                              className="text-[10px] px-1.5 py-0.5"
                            >
                              {r.position}
                            </Badge>
                          )}
                          {r.nflTeam && (
                            <span className="text-[11px] opacity-60">
                              {r.nflTeam}
                            </span>
                          )}
                        </div>
                      </div>
                    </CommandItem>
                  ))}
                </CommandGroup>
              </>
            )}
            <CommandGroup heading="Players">
              {suggestions?.map((s) => (
                <CommandItem
                  key={s.playerId}
                  className="
                        hover:bg-emerald-500/15
                        [&[aria-selected=true]]:bg-transparent [&[aria-selected=true]]:text-inherit
                      "
                  value={s.fullName}
                  onSelect={() => {
                    selectPlayer(s.playerId);
                    setQuery(s.fullName);
                    saveRecent({
                      playerId: s.playerId,
                      fullName: s.fullName,
                      position: s.position,
                      nflTeam: s.nflTeam,
                      ts: Date.now(),
                    });
                  }}
                >
                  <div className="flex w-full items-center justify-between gap-4">
                    <div className="font-medium">{s.fullName}</div>
                    <div className="flex items-center gap-2">
                      <Badge variant="secondary">{s.position}</Badge>
                      <span className="text-xs opacity-70">{s.nflTeam}</span>
                    </div>
                  </div>
                </CommandItem>
              ))}
            </CommandGroup>
          </CommandList>
        </Command>
      </Card>

      {selectedId && (
        <PlayerCard
          detail={playerDetail ?? null}
          detailLoading={loadingDetail}
          fallback={selectedFallback}
          ownership={ownership ?? null}
          ownershipLoading={loadingOwnership}
        />
      )}

      <OwnershipResults
        ownership={ownership ?? null}
        loading={loadingOwnership}
      />
    </section>
  );
}

function OwnershipResults({
  ownership,
  loading,
}: {
  ownership: PlayerOwnership | null;
  loading: boolean;
}) {
  if (loading)
    return <Card className="p-4 text-sm opacity-70">Loading ownership…</Card>;
  if (!ownership) return null;

  const groups = groupBy(ownership.ownerships, (o) => o.provider);

  return (
    <Card className="p-4">
      <div className="mb-3 font-semibold">
        Ownership for{" "}
        <span className="text-emerald-600">{ownership.fullName}</span>
      </div>
      <div className="space-y-3">
        {Object.entries(groups).map(([provider, entries]) => (
          <div
            key={provider}
            className="rounded-xl border border-border/40 p-4 bg-card/50 space-y-3"
          >
            <div className="mb-2 text-xs uppercase tracking-wide text-muted-foreground">
              {provider}
            </div>
            <ul className="space-y-3">
              {entries.map((e) => (
                <li
                  key={`${provider}-${e.leagueId}`}
                  className="flex items-center justify-between"
                >
                  <div>
                    <div className="font-semibold text-base">
                      {e.leagueName ?? e.leagueId}
                    </div>
                    {e.ownerName && (
                      <div className="text-xs text-muted-foreground mt-0.5">
                        {e.ownerName}
                        {e.teamName ? ` — ${e.teamName}` : ""}
                      </div>
                    )}
                  </div>
                  {e.teamId ? (
                    <Badge className="bg-emerald-600 text-white hover:bg-emerald-600/90 text-xs px-3 py-1">
                      Owned
                    </Badge>
                  ) : (
                    <Badge variant="secondary" className="text-xs px-3 py-1">
                      Free Agent
                    </Badge>
                  )}
                </li>
              ))}
            </ul>
          </div>
        ))}
      </div>
    </Card>
  );
}

function groupBy<T, K extends string | number>(
  items: T[],
  key: (t: T) => K,
): Record<K, T[]> {
  return items.reduce(
    (acc, item) => {
      const k = key(item);
      (acc[k] ||= []).push(item);
      return acc;
    },
    {} as Record<K, T[]>,
  );
}
