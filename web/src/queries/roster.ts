import { useQueries, useQuery, keepPreviousData } from "@tanstack/react-query";
import { getRosters } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { Roster } from "@/types/dtos";

const rosterQuery = (provider: string, leagueId: string) => ({
  queryKey: ["roster", provider, leagueId],
  queryFn: ({ signal }: { signal: AbortSignal }) =>
    getRosters(provider, leagueId, signal),
  staleTime: 60_000,
});

export function useRostersQuery(
  provider: string,
  leagueId: string,
  enabled = true,
) {
  return useQuery<Roster, HttpError>({
    ...rosterQuery(provider, leagueId),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
  });
}

/** One roster query per league, sharing the single-league query's cache entries. */
export function useRostersFor(
  leagues: { provider: string; leagueId: string }[],
) {
  return useQueries({
    queries: leagues.map((l) => ({
      ...rosterQuery(l.provider, l.leagueId),
      enabled: !!l.provider && !!l.leagueId,
    })),
  });
}
