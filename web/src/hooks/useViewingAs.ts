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
  const id = `${league.provider}:${league.leagueId}`;
  const [state, setState] = useState(() => ({
    id,
    stored: readViewingAs(league),
  }));
  // Re-read storage when the league changes (derived-state reset during render).
  let stored = state.stored;
  if (state.id !== id) {
    stored = readViewingAs(league);
    setState({ id, stored });
  }

  const select = useCallback(
    (teamId: string) => {
      writeViewingAs(league, teamId);
      setState({ id, stored: teamId });
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [id],
  );
  const clear = useCallback(() => {
    clearViewingAs(league);
    setState({ id, stored: null });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  const teamId = resolveViewingAs({ teams, stored, ownedByMeTeamIds });
  return { teamId, select, clear };
}
