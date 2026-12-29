import { useQuery } from "@tanstack/react-query";
import { getPlayoffs } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { Playoffs } from "@/types/dtos";

/**
 * The league's playoffs. Never refreshed on its own (no focus or reconnect refetch); the Playoffs
 * tab passes `onOpen` to read again each time it opens.
 */
export function usePlayoffsQuery(
  provider: string,
  leagueId: string,
  onOpen = false,
) {
  return useQuery<Playoffs, HttpError>({
    queryKey: ["playoffs", provider, leagueId],
    queryFn: ({ signal }) => getPlayoffs(provider, leagueId, signal),
    enabled: !!provider && !!leagueId,
    staleTime: 60_000,
    refetchOnMount: onOpen ? "always" : true,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
}
