import { useQuery } from "@tanstack/react-query";
import { getLeagues } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { ConfiguredLeague } from "@/types/dtos";

export function useLeaguesQuery(enabled = true) {
  return useQuery<ConfiguredLeague[], HttpError>({
    queryKey: ["leagues"],
    queryFn: ({ signal }) => getLeagues(signal),
    enabled,
    staleTime: 60_000,
  });
}
