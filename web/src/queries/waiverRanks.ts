import { useQuery } from "@tanstack/react-query";
import { getWaiverRanks } from "@/lib/apiClient";

export function useWaiverRanks() {
  return useQuery({
    queryKey: ["waiver-ranks"],
    queryFn: ({ signal }) => getWaiverRanks(signal),
    staleTime: 60_000,
  });
}
