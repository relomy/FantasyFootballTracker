import { useEffect } from "react";
import { useDebounce } from "use-debounce";
import { toast } from "sonner";
import { usePlayerSuggest } from "@/queries/playerSearch";

const MIN_QUERY = 2;

/** Debounced suggestions for the typed text, plus whether the search has settled empty. */
export function useSuggestions(text: string) {
  const [debounced] = useDebounce(text, 300);
  const suggest = usePlayerSuggest(debounced);
  const searching = text.trim().length >= MIN_QUERY;
  const hits = searching ? (suggest.data ?? []) : [];
  const settled = debounced === text && !suggest.isFetching;

  useEffect(() => {
    if (suggest.error) toast.error("Failed to search players");
  }, [suggest.error]);

  return {
    searching,
    hits,
    noResults: searching && settled && hits.length === 0,
  };
}
