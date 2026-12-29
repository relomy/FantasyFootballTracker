// GET /api/leagues/{provider}/{leagueId}/matchup?teamId=. The first two teams of each league play
// each other, so the third has no pairing yet and shows the neutral state. Harbor League has no
// scores yet; the other two are mid-game.
import type { Matchup } from "@/types/dtos";
import { fixturePlayer, lite } from "./players.ts";
import { rosters } from "./rosters.ts";

const WEEK = 9;

/** The scores of the first two teams, in team order. */
const SCORES: Record<keyof typeof rosters, [number | null, number | null]> = {
  "mock-sl-1": [96.5, 78.94],
  "mock-sl-2": [null, null],
  "mock-espn-1": [87.46, 102.1],
};

const isLeague = (id: string): id is keyof typeof rosters => id in rosters;

function scoresOf(leagueId: keyof typeof rosters, index: number) {
  const [first, second] = SCORES[leagueId];
  return index === 0
    ? { yours: first, theirs: second }
    : { yours: second, theirs: first };
}

/** The pairing for a team of a configured league; null when the league is not one. */
export function matchupFor(leagueId: string, teamId: string): Matchup | null {
  if (!isLeague(leagueId)) return null;
  const teams = rosters[leagueId];
  const index = teams.findIndex((t) => t.team.teamId === teamId);
  const opponent = index === 0 ? teams[1] : index === 1 ? teams[0] : undefined;
  if (!opponent) return { week: WEEK, opponent: null, starters: [] };
  return {
    week: WEEK,
    scores: scoresOf(leagueId, index),
    opponent: opponent.team,
    starters: opponent.players
      .filter((p) => p.slot === "starter")
      .map((p) =>
        Object.assign(lite(fixturePlayer(p.playerId)), {
          opponentDefense: p.opponentDefense,
        }),
      ),
  };
}
