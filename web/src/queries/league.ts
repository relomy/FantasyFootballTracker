import { useQuery, keepPreviousData } from "@tanstack/react-query";
import { getLeague } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { League } from "@/types/dtos";

export function useLeagueQuery(
  provider: string,
  leagueId: string,
  enabled = true,
) {
  return useQuery<League, HttpError>({
    queryKey: ["league", provider, leagueId],
    queryFn: ({ signal }) => getLeague(provider, leagueId, signal),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
  });
}
