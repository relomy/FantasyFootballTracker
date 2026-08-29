import { useQuery, keepPreviousData } from "@tanstack/react-query";
import { getRosters } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { Roster } from "@/types/dtos";

export function useRostersQuery(
  provider: string,
  leagueId: string,
  enabled = true,
) {
  return useQuery<Roster, HttpError>({
    queryKey: ["roster", provider, leagueId],
    queryFn: ({ signal }) => getRosters(provider, leagueId, signal),
    enabled: enabled && !!provider && !!leagueId,
    placeholderData: keepPreviousData,
    staleTime: 60_000,
  });
}
