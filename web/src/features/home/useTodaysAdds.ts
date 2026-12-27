import { useTrendingPlayers } from "@/queries/trending";
import type { TrendingSection } from "@/types/dtos";

// The most the API returns, so "not being added" covers as much of Sleeper as it can.
const LIMIT = 100;

export type TodaysAdds =
  | { state: "loading" }
  | { state: "failed" }
  | { state: "ready"; section: TrendingSection };

/** Sleeper's most added players of the last 24 hours; "failed" is never an empty list. */
export function useTodaysAdds(): TodaysAdds {
  const { data, isPending, isError } = useTrendingPlayers(24, LIMIT);
  if (isError) return { state: "failed" };
  if (isPending || !data) return { state: "loading" };
  const { adds } = data;
  return adds.isUnavailable && adds.items.length === 0
    ? { state: "failed" }
    : { state: "ready", section: adds };
}
