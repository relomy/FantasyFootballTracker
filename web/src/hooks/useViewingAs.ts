// "Viewing as": which team is mine in a league. The one rule, for one league or many:
// an explicit stored pick wins only while that team exists in the league; otherwise the
// single team the server marks owned-by-me; otherwise none. Never the first team (#46).
// A stale pick is ignored, not deleted: it applies again if the team comes back.
import { useCallback, useState } from "react";

type LeagueRef = { provider: string; leagueId: string };
type TeamRef = { teamId: string; ownedByMe: boolean };

/** Whether a team record says it is mine; false reads neutral, never "not mine". */
const isMine = (t: TeamRef): boolean => t.ownedByMe;

const key = (l: LeagueRef) =>
  `fft-viewing-as:${encodeURIComponent(l.provider)}:${encodeURIComponent(l.leagueId)}`;

function readPick(league: LeagueRef): string | null {
  try {
    return localStorage.getItem(key(league)) || null;
  } catch {
    return null;
  }
}

function writePick(league: LeagueRef, teamId: string | null): void {
  try {
    if (teamId) localStorage.setItem(key(league), teamId);
    else localStorage.removeItem(key(league));
  } catch {
    // ignore storage failures (private mode, etc.)
  }
}

/** The item when there is exactly one; undefined for none or several. */
const onlyOne = <T>(items: T[]): T | undefined =>
  items.length === 1 ? items[0] : undefined;

// Not "resolve": GLOSSARY.md reserves that verb for player id → player detail.
function chooseTeam(teams: TeamRef[], pick: string | null): string | null {
  if (pick && teams.some((t) => t.teamId === pick)) return pick;
  const mine = onlyOne(teams.filter(isMine));
  return mine ? mine.teamId : null;
}

/** The Viewing-as team id in a league with these teams, or null when no team applies. */
export function viewingAsTeam(
  league: LeagueRef,
  teams: TeamRef[],
): string | null {
  return chooseTeam(teams, readPick(league));
}

/** The Viewing-as team for one league, with the user's pick and clear actions. */
export function useViewingAs(league: LeagueRef, teams: TeamRef[]) {
  const { provider, leagueId } = league;
  const id = `${provider}:${leagueId}`;
  const [state, setState] = useState(() => ({
    id,
    pick: readPick({ provider, leagueId }),
  }));
  // Re-read storage when the league changes (derived-state reset during render).
  let pick = state.pick;
  if (state.id !== id) {
    pick = readPick({ provider, leagueId });
    setState({ id, pick });
  }

  const setPick = useCallback(
    (teamId: string | null) => {
      writePick({ provider, leagueId }, teamId);
      setState({ id, pick: teamId });
    },
    [id, provider, leagueId],
  );
  const select = useCallback((teamId: string) => setPick(teamId), [setPick]);
  const clear = useCallback(() => setPick(null), [setPick]);

  return { teamId: chooseTeam(teams, pick), select, clear };
}
