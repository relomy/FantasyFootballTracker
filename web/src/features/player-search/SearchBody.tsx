import type { Recent } from "@/lib/recents";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { ConfiguredLeague, Player, TrendingPlayers } from "@/types/dtos";
import { EmptyState } from "./EmptyState";
import { NoResults } from "./NoResults";
import { ResultsList } from "./ResultsList";
import type { Delta } from "./StateChip";

type Props = {
  text: string;
  searching: boolean;
  hits: Player[];
  noResults: boolean;
  selectedId: string | null;
  leagues: ConfiguredLeague[];
  meta: LeagueMetaMap;
  deltas: Map<string, Delta>;
  trending: TrendingPlayers | undefined;
  recents: Recent[];
  onOpen: (p: Player) => void;
  onClearText: () => void;
  onClearRecents: () => void;
};

/** What sits under the search box: empty state, results, searching or no-results. */
export function SearchBody(p: Props) {
  if (!p.searching)
    return (
      <EmptyState
        trending={p.trending}
        meta={p.meta}
        leagues={p.leagues}
        recents={p.recents}
        onClearRecents={p.onClearRecents}
      />
    );
  if (p.noResults) return <NoResults query={p.text} onClear={p.onClearText} />;
  if (p.hits.length === 0)
    return (
      <p className="py-6 text-center text-sm text-muted-foreground">
        Searching…
      </p>
    );
  return (
    <ResultsList
      hits={p.hits}
      query={p.text}
      selectedId={p.selectedId}
      leagues={p.leagues}
      meta={p.meta}
      deltas={p.deltas}
      onOpen={p.onOpen}
    />
  );
}
