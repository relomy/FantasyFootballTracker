import { useTrendingPlayers } from "@/queries/trending";
import type { TrendingSection } from "@/types/dtos";

// The most the API returns, so "not being added" covers as much of Sleeper as it can.
const LIMIT = 100;

export type TodaysList =
  | { state: "loading" }
  | { state: "failed" }
  | { state: "ready"; section: TrendingSection };

/** Sleeper's most added and most dropped of the last 24 hours; "failed" is never empty. */
export function useTodaysMoves(): { adds: TodaysList; drops: TodaysList } {
  const { data, isPending, isError } = useTrendingPlayers(24, LIMIT);
  const list = (section: TrendingSection | undefined): TodaysList => {
    if (isError) return { state: "failed" };
    if (isPending || !section) return { state: "loading" };
    return section.isUnavailable && section.items.length === 0
      ? { state: "failed" }
      : { state: "ready", section };
  };
  return { adds: list(data?.adds), drops: list(data?.drops) };
}
