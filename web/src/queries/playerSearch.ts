import { useQueries, useQuery } from "@tanstack/react-query";
import { suggestPlayers, getOwnership, getPlayer } from "@/lib/apiClient";

export function usePlayerSuggest(query: string, enabled = true) {
  return useQuery({
    queryKey: ["player-suggest", query],
    queryFn: ({ signal }) => suggestPlayers(query, 10, signal),
    enabled: enabled && query.trim().length >= 2,
    staleTime: 60_000,
  });
}

export function useGetPlayer(playerId: string, enabled = true) {
  return useQuery({
    queryKey: ["player", playerId],
    queryFn: ({ signal }) => getPlayer(playerId, signal),
    enabled: enabled && !!playerId,
    staleTime: 60_000,
  });
}

/** Detail for many players at once; entries line up with `ids` (data undefined until loaded). */
export function usePlayersFor(ids: string[]) {
  return useQueries({
    queries: ids.map((id) => ({
      queryKey: ["player", id],
      queryFn: ({ signal }: { signal: AbortSignal }) => getPlayer(id, signal),
      staleTime: 60_000,
    })),
  });
}

/** Ownership for many players at once; entries line up with `ids` (data undefined until loaded). */
export function useOwnershipFor(ids: string[]) {
  return useQueries({
    queries: ids.map((id) => ({
      queryKey: ["ownership", id],
      queryFn: ({ signal }: { signal: AbortSignal }) =>
        getOwnership(id, signal),
      staleTime: 60_000,
    })),
  });
}

export function useGetOwnership(playerId: string, enabled = true) {
  return useQuery({
    queryKey: ["ownership", playerId],
    queryFn: ({ signal }) => getOwnership(playerId, signal),
    enabled: enabled && !!playerId,
    staleTime: 0,
  });
}
