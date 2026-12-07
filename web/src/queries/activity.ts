import { useQuery, keepPreviousData } from "@tanstack/react-query";
import { getActivity } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { ActivityEntry } from "@/types/dtos";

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
