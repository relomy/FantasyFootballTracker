import { useTrendingPlayers } from "./trending";

// The most the API returns, so as many rostered players as possible are found.
const ROSTER_LIMIT = 100;

/** The 24h and 7d lists as read against a roster; callers share the cached answers. */
export function useRosterTrending() {
  const day = useTrendingPlayers(24, ROSTER_LIMIT);
  const week = useTrendingPlayers(168, ROSTER_LIMIT);
  return { day, week };
}
