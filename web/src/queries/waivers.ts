import { useQuery, keepPreviousData } from "@tanstack/react-query";
import { getWaivers } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { WaiverEntry } from "@/types/dtos";

export function useWaiversQuery(
  provider: string,
  leagueId: string,
  week?: number,
  enabled = true,
) {
  return useQuery<WaiverEntry[], HttpError>({
    queryKey: ["waivers", provider, leagueId, week ?? "latest"],
    queryFn: ({ signal }) => getWaivers(provider, leagueId, week, signal),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
    staleTime: 60_000,
  });
}
