import { useCallback, useState } from "react";
import {
  clearViewingAs,
  readViewingAs,
  resolveViewingAs,
  writeViewingAs,
} from "@/lib/viewingAs";

type LeagueRef = { provider: string; leagueId: string };

/**
 * Selected "Viewing as" team for a league. Null until the user picks one (or a
 * single `ownedByMe` team is supplied); never defaults to the first team.
 */
export function useViewingAs(
  league: LeagueRef,
  teams: { teamId: string }[],
  ownedByMeTeamIds?: string[],
) {
  const { provider, leagueId } = league;
  const id = `${provider}:${leagueId}`;
  const [state, setState] = useState(() => ({
    id,
    stored: readViewingAs({ provider, leagueId }),
  }));
  // Re-read storage when the league changes (derived-state reset during render).
  let stored = state.stored;
  if (state.id !== id) {
    stored = readViewingAs({ provider, leagueId });
    setState({ id, stored });
  }

  const select = useCallback(
    (teamId: string) => {
      writeViewingAs({ provider, leagueId }, teamId);
      setState({ id: `${provider}:${leagueId}`, stored: teamId });
    },
    [provider, leagueId],
  );
  const clear = useCallback(() => {
    clearViewingAs({ provider, leagueId });
    setState({ id: `${provider}:${leagueId}`, stored: null });
  }, [provider, leagueId]);

  const teamId = resolveViewingAs({ teams, stored, ownedByMeTeamIds });
  return { teamId, select, clear };
}
