import { useQuery } from "@tanstack/react-query";
import { getWaiverRanks } from "@/lib/apiClient";
import type { ExpertPanel } from "@/types/dtos";

/** One Expert panel's ranks; a panel is fetched only once it is asked for. */
export function useWaiverRanks(panel: ExpertPanel) {
  return useQuery({
    queryKey: ["waiver-ranks", panel],
    queryFn: ({ signal }) => getWaiverRanks(panel, signal),
    staleTime: 60_000,
  });
}
