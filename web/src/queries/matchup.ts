import { useQuery } from "@tanstack/react-query";
import { getMatchup } from "@/lib/apiClient";
import type { HttpError } from "@/lib/apiClient";
import type { Matchup } from "@/types/dtos";

/** The team's opponent this week; idle until a team is chosen, and never another team's pairing. */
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
  });
}
