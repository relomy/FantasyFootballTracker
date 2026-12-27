// The provider pages a league's buttons open. The one place their addresses are built.

type Ref = { provider: string; leagueId: string };

const ESPN = "https://fantasy.espn.com/football";
const sleeper = (leagueId: string) =>
  `https://sleeper.com/leagues/${encodeURIComponent(leagueId)}`;

/** Where a player is added in this league. */
export const addPlayersLink = ({ provider, leagueId }: Ref): string =>
  provider === "espn"
    ? `${ESPN}/players/add?leagueId=${encodeURIComponent(leagueId)}`
    : `${sleeper(leagueId)}/players`;

/** A team's page; Sleeper has one address per league, whoever the team. */
export const teamLink = (
  { provider, leagueId }: Ref,
  teamId: string,
): string =>
  provider === "espn"
    ? `${ESPN}/team?leagueId=${encodeURIComponent(leagueId)}&teamId=${encodeURIComponent(teamId)}`
    : `${sleeper(leagueId)}/team`;
