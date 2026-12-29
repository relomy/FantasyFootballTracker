import { useQuery } from "@tanstack/react-query";
import { getMatchup } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { Matchup } from "@/types/dtos";

/**
 * The team's opponent this week; idle until a team is chosen, and never another team's pairing.
 * Scores are read when the view opens and on Refresh, never on focus or reconnect.
 */
export function useMatchupQuery(
  provider: string,
  leagueId: string,
  teamId: string | null,
) {
  return useQuery<Matchup, HttpError>({
    queryKey: ["matchup", provider, leagueId, teamId],
    queryFn: ({ signal }) =>
      getMatchup(provider, leagueId, teamId ?? "", signal),
    enabled: !!provider && !!leagueId && !!teamId,
    staleTime: 60_000,
    refetchOnMount: (query) => (query.state.data?.scores ? "always" : true),
    refetchOnWindowFocus: (query) => !query.state.data?.scores,
    refetchOnReconnect: (query) => !query.state.data?.scores,
  });
}
