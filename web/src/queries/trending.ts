import { useQuery } from "@tanstack/react-query";
import { getTrendingPlayers } from "@/lib/apiClient";

export function useTrendingPlayers(lookbackHours: number, limit = 25) {
  return useQuery({
    queryKey: ["trending-players", lookbackHours, limit],
    queryFn: ({ signal }) => getTrendingPlayers(lookbackHours, limit, signal),
    staleTime: 60_000,
  });
}
