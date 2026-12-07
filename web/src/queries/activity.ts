import { useQueries, useQuery, keepPreviousData } from "@tanstack/react-query";
import { getActivity } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { ActivityEntry, ConfiguredLeague } from "@/types/dtos";

export function useActivityQuery(
  provider: string,
  leagueId: string,
  enabled = true,
) {
  return useQuery<ActivityEntry[], HttpError>({
    queryKey: ["activity", provider, leagueId],
    queryFn: ({ signal }) => getActivity(provider, leagueId, 2, signal),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
    staleTime: 60_000,
  });
}

/** Activity for several leagues at once; entries line up with `leagues`. */
export function useActivityForLeagues(
  leagues: ConfiguredLeague[],
  weeks: number,
) {
  return useQueries({
    queries: leagues.map((l) => ({
      queryKey: ["activity", l.provider, l.leagueId, weeks],
      queryFn: ({ signal }: { signal: AbortSignal }) =>
        getActivity(l.provider, l.leagueId, weeks, signal),
      staleTime: 60_000,
    })),
  });
}
