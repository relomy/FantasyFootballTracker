// "Viewing as" team per league. There is NO default: never the first team (#46).
// An explicit stored choice wins; otherwise a single unambiguous `ownedByMe`
// signal may be used; otherwise nothing is selected.
type LeagueRef = { provider: string; leagueId: string };

const key = (l: LeagueRef) =>
  `fft-viewing-as:${encodeURIComponent(l.provider)}:${encodeURIComponent(l.leagueId)}`;

export function readViewingAs(league: LeagueRef): string | null {
  try {
    return localStorage.getItem(key(league)) || null;
  } catch {
    return null;
  }
}

export function writeViewingAs(league: LeagueRef, teamId: string): void {
  try {
    localStorage.setItem(key(league), teamId);
  } catch {
    // ignore storage failures (private mode, etc.)
  }
}

export function clearViewingAs(league: LeagueRef): void {
  try {
    localStorage.removeItem(key(league));
  } catch {
    // ignore storage failures
  }
}

/** Pick the viewing-as team id from known teams, or null when nothing is selected. */
export function resolveViewingAs(input: {
  teams: { teamId: string }[];
  stored: string | null;
  ownedByMeTeamIds?: string[];
}): string | null {
  const exists = (id: string) => input.teams.some((t) => t.teamId === id);
  if (input.stored && exists(input.stored)) return input.stored;
  const mine = (input.ownedByMeTeamIds ?? []).filter(exists);
  return mine.length === 1 ? mine[0] : null;
}
