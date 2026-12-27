import { useQueries, useQuery, keepPreviousData } from "@tanstack/react-query";
import { getActivity } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { ActivityEntry, ConfiguredLeague } from "@/types/dtos";

/** Stable key for one configured league across providers. */
export const leagueKey = (l: Pick<ConfiguredLeague, "provider" | "leagueId">) =>
  `${l.provider}:${l.leagueId}`;

/** The one place a league's activity query is defined, so every reader stays in step. */
function activityOptions(provider: string, leagueId: string, weeks: number) {
  return {
    queryKey: ["activity", provider, leagueId, weeks] as const,
    queryFn: ({ signal }: { signal: AbortSignal }) =>
      getActivity(provider, leagueId, weeks, signal),
    staleTime: 60_000,
  };
}

/** How many NFL weeks of moves the Teams page shows. */
export const RECENT_WEEKS = 2;

export function useActivityQuery(
  provider: string,
  leagueId: string,
  enabled = true,
) {
  return useQuery<ActivityEntry[], HttpError>({
    ...activityOptions(provider, leagueId, RECENT_WEEKS),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
  });
}

/** Activity for several leagues at once; entries line up with `leagues`. */
export function useActivityForLeagues(
  leagues: ConfiguredLeague[],
  weeks: number,
) {
  return useQueries({
    queries: leagues.map((l) => activityOptions(l.provider, l.leagueId, weeks)),
  });
}
