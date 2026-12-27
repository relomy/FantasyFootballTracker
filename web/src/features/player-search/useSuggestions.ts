import { useDebounce } from "use-debounce";
import { usePlayerSuggest } from "@/queries/playerSearch";

const MIN_QUERY = 2;

/** The answer on screen is for the typed text: a long enough one, fetched and done. */
const isSettled = (text: string, debounced: string, fetching: boolean) =>
  text.trim().length >= MIN_QUERY && debounced === text && !fetching;

/** Debounced suggestions for the typed text, plus whether the search settled empty or failed. */
export function useSuggestions(text: string) {
  const [debounced] = useDebounce(text, 300);
  const suggest = usePlayerSuggest(debounced);
  const searching = text.trim().length >= MIN_QUERY;
  const hits = searching ? (suggest.data ?? []) : [];
  const settled = isSettled(text, debounced, suggest.isFetching);

  return {
    searching,
    hits,
    failed: settled && suggest.isError,
    noResults: settled && suggest.isSuccess && hits.length === 0,
    onRetry: () => void suggest.refetch(),
  };
}
