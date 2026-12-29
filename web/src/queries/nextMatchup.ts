import { useQuery } from "@tanstack/react-query";
import { getNextMatchup, type HttpError } from "@/lib/apiClient";
import type { NextMatchup, NextMatchupAnswer } from "@/types/dtos";

/**
 * The player's Next matchup; "unchecked" when it couldn't be read. Null when there is nothing to
 * say: no player id, not offered, no game, or still being read.
 */
export function useNextMatchup(
  playerId: string | undefined,
): NextMatchup | "unchecked" | null {
  const { data, isError } = useQuery<NextMatchupAnswer, HttpError>({
    queryKey: ["next-matchup", playerId],
    queryFn: ({ signal }) => getNextMatchup(playerId ?? "", signal),
    enabled: !!playerId,
    staleTime: 60_000,
  });
  const answer = data?.nextMatchup;
  if (answer?.state === "known") return answer.value;
  return answer || isError ? "unchecked" : null;
}
