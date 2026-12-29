// GET /api/leagues/{provider}/{leagueId}/matchup?teamId=. The first two teams of each league play
// each other, so the third has no pairing yet and shows the neutral state.
import type { Matchup } from "@/types/dtos";
import { fixturePlayer, lite } from "./players.ts";
import { rosters } from "./rosters.ts";

const WEEK = 9;

const isLeague = (id: string): id is keyof typeof rosters => id in rosters;

/** The pairing for a team of a configured league; null when the league is not one. */
export function matchupFor(leagueId: string, teamId: string): Matchup | null {
  if (!isLeague(leagueId)) return null;
  const teams = rosters[leagueId];
  const index = teams.findIndex((t) => t.team.teamId === teamId);
  const opponent = index === 0 ? teams[1] : index === 1 ? teams[0] : undefined;
  if (!opponent) return { week: WEEK, opponent: null, starters: [] };
  return {
    week: WEEK,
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
