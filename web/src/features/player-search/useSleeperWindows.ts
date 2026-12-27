import { staleNotes } from "@/lib/sleeperCounts";
import { useTrendingPlayers } from "@/queries/trending";
import type { TrendingPlayers } from "@/types/dtos";

// The most the API returns, so as many players as possible are found. 24h and 7d share the
// cached answers of useRosterTrending.
const LIMIT = 100;

export type SleeperWindow = { label: string } & (
  | { state: "pending" }
  | { state: "failed" }
  // A count is absent when the player is outside that list, never zero.
  | {
      state: "read";
      added?: number;
      dropped?: number;
      missed: string[];
      stale: string[];
    }
);

type Read = { data?: TrendingPlayers; isError: boolean };

function windowOf(
  label: string,
  { data, isError }: Read,
  playerId: string,
): SleeperWindow {
  if (isError) return { label, state: "failed" };
  if (!data) return { label, state: "pending" };
  const countIn = (items: TrendingPlayers["adds"]["items"]) =>
    items.find((t) => t.player.playerId === playerId)?.activityCount;
  const added = countIn(data.adds.items);
  const dropped = countIn(data.drops.items);
  const missed = [
    ...(data.adds.isUnavailable ? ["adds"] : []),
    ...(data.drops.isUnavailable ? ["drops"] : []),
  ];
  // With nothing found and a list unread, "not in the top 100" can't be said.
  return missed.length > 0 && added === undefined && dropped === undefined
    ? { label, state: "failed" }
    : {
        label,
        state: "read",
        added,
        dropped,
        missed,
        stale: staleNotes([data.adds, data.drops]),
      };
}

/** Sleeper's add and drop counts for one player over 4 hours, 24 hours and 7 days. */
export function useSleeperWindows(playerId: string): SleeperWindow[] {
  const short = useTrendingPlayers(4, LIMIT);
  const day = useTrendingPlayers(24, LIMIT);
  const week = useTrendingPlayers(168, LIMIT);
  return [
    windowOf("4 hours", short, playerId),
    windowOf("24 hours", day, playerId),
    windowOf("7 days", week, playerId),
  ];
}
