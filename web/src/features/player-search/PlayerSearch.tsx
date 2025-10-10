import { useEffect, useState } from "react";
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
import { toast } from "sonner";
import { usePlayerSuggest, useGetOwnership } from "@/queries/playerSearch";
import { PlayerOwnership } from "@/types/dtos";

export default function PlayerSearch() {
  const [query, setQuery] = useState("");
  const [debouncedQuery] = useDebounce(query, 300); // 👈 300 ms debouncev
  const [selectedId, setSelectedId] = useState<string | null>(null);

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

  useEffect(() => {
    if (suggestError) toast.error("Failed to search players");
  }, [suggestError]);

  useEffect(() => {
    if (ownershipError) toast.error("Failed to load ownership");
    if (!loadingOwnership && ownership) {
      const owned = ownership.ownerships.filter((o) => o.teamId).length;
      const total = ownership.ownerships.length;
      toast.success(
        `${owned}/${total} leagues: ${owned > 0 ? "owned" : "free agent"}`
      );
    }
  }, [ownership, loadingOwnership, ownershipError]);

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
              <div className="p-3 text-sm opacity-70">Searching…</div>
            )}
            <CommandEmpty>No results</CommandEmpty>
            <CommandGroup heading="Players">
              {suggestions?.map((s) => (
                <CommandItem
                  key={s.playerId}
                  value={s.fullName}
                  onSelect={() => {
                    setSelectedId(s.playerId);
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
      <div className="space-y-4">
        {Object.entries(groups).map(([provider, entries]) => (
          <div key={provider}>
            <div className="mb-1 text-sm uppercase tracking-wide opacity-70">
              {provider}
            </div>
            <ul className="space-y-1 text-sm">
              {entries.map((e) => (
                <li
                  key={`${provider}-${e.leagueId}`}
                  className="flex justify-between"
                >
                  <span>{e.leagueName ?? e.leagueId}</span>
                  <span
                    className={e.teamId ? "text-emerald-600" : "opacity-60"}
                  >
                    {e.teamId
                      ? `${e.teamName ?? e.teamId} — ${
                          e.ownerName ?? "Unknown"
                        }`
                      : "Free Agent"}
                  </span>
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
  key: (t: T) => K
): Record<K, T[]> {
  return items.reduce((acc, item) => {
    const k = key(item);
    (acc[k] ||= []).push(item);
    return acc;
  }, {} as Record<K, T[]>);
}
