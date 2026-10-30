import { useEffect, useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { useDebounce } from "use-debounce";
import { toast } from "sonner";
import { addRecent, clearRecents, readRecents } from "@/lib/recents";
import { usePlayerSuggest } from "@/queries/playerSearch";
import { useTrendingPlayers } from "@/queries/trending";
import type { Player } from "@/types/dtos";
import { EmptyState } from "./EmptyState";
import { NoResults } from "./NoResults";
import { PlayerDetail } from "./PlayerDetail";
import { ResultsList } from "./ResultsList";
import { SearchBox } from "./SearchBox";
import { buildDeltas } from "./deltas";
import { useLeagueContext } from "./useLeagueContext";

const MIN_QUERY = 2;

/** Search text mirrored to the `q` URL param; the open player lives in `playerId`. */
function useSearchText() {
  const [params, setParams] = useSearchParams();
  const [text, setText] = useState(params.get("q") ?? "");
  const change = (v: string) => {
    setText(v);
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        if (v) next.set("q", v);
        else next.delete("q");
        return next;
      },
      { replace: true },
    );
  };
  const selectedId = params.get("playerId");
  const closeDetail = () =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        next.delete("playerId");
        return next;
      },
      { replace: true },
    );
  return { text, change, selectedId, closeDetail };
}

export default function PlayerSearch() {
  const { text, change, selectedId, closeDetail } = useSearchText();
  const [debounced] = useDebounce(text, 300);
  const { leagues, meta } = useLeagueContext();
  const trending = useTrendingPlayers(24).data;
  const deltas = useMemo(() => buildDeltas(trending), [trending]);
  const [recents, setRecents] = useState(readRecents);

  const searching = text.trim().length >= MIN_QUERY;
  const suggest = usePlayerSuggest(debounced);
  const hits = searching ? (suggest.data ?? []) : [];
  const settled = debounced === text && !suggest.isFetching;
  const noResults = searching && settled && hits.length === 0;

  useEffect(() => {
    if (suggest.error) toast.error("Failed to search players");
  }, [suggest.error]);

  const open = (p: Player) => setRecents(addRecent(p));

  return (
    <section className={`mx-auto ${selectedId ? "max-w-6xl" : "max-w-3xl"}`}>
      <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">
        Players
      </h1>
      <p className="mt-1 text-sm text-muted-foreground">
        Look anyone up and see where they stand in each of your leagues.
      </p>
      <div
        className={`mt-6 grid items-start gap-6 ${selectedId ? "lg:grid-cols-5" : ""}`}
      >
        <div
          className={`space-y-4 ${selectedId ? "hidden lg:col-span-2 lg:block" : ""}`}
        >
          <SearchBox value={text} onChange={change} />
          {searching && hits.length > 0 && (
            <ResultsList
              hits={hits}
              query={text}
              selectedId={selectedId}
              leagues={leagues}
              meta={meta}
              deltas={deltas}
              onOpen={open}
            />
          )}
          {searching && !noResults && hits.length === 0 && (
            <p className="py-6 text-center text-sm text-muted-foreground">
              Searching…
            </p>
          )}
          {noResults && <NoResults query={text} onClear={() => change("")} />}
          {!searching && (
            <EmptyState
              trending={trending}
              meta={meta}
              recents={recents}
              onClearRecents={() => setRecents(clearRecents())}
            />
          )}
        </div>
        {selectedId && (
          <div className="lg:col-span-3">
            <PlayerDetail
              playerId={selectedId}
              delta={deltas.get(selectedId)}
              leagues={leagues}
              meta={meta}
              onBack={closeDetail}
            />
          </div>
        )}
      </div>
    </section>
  );
}
