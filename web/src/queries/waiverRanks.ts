import { useQuery } from "@tanstack/react-query";
import { getWaiverRanks } from "@/lib/apiClient";
import type { ExpertPanel } from "@/types/dtos";

/** One Expert panel's ranks; a panel is fetched only once it is asked for. */
export function useWaiverRanks(panel: ExpertPanel, enabled = true) {
  return useQuery({
    queryKey: ["waiver-ranks", panel],
    queryFn: ({ signal }) => getWaiverRanks(panel, signal),
    enabled,
    staleTime: 60_000,
  });
}
