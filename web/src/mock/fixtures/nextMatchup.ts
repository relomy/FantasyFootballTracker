// GET /api/players/{id}/next-matchup. This week's games are This week's (defense.ts); the rest
// cover a game already played, a bye and a tough defense.
import type { NextMatchup, NextMatchupAnswer } from "@/types/dtos";
import { AVERAGE, OPPONENTS } from "./defense.ts";
import { MOCK_NFL_WEEK, playerById } from "./players.ts";

type Game = [
  opponent: string,
  rank: number,
  pointsAllowed: number,
  weeksAway?: number,
  afterBye?: boolean,
];

const GAMES: Record<string, Game> = {
  ...OPPONENTS,
  ATL: ["NO", 19, 21.6],
  BUF: ["MIA", 4, 12.7],
  GB: ["CHI", 6, 28.1],
  LAR: ["ARI", 30, 38.2, 1],
  MIA: ["BUF", 17, 20.4, 1, true],
  NYJ: ["NE", 13, 31.2, 1, true],
  PHI: ["NYG", 27, 37.5],
};

export function nextMatchupFor(playerId: string): NextMatchupAnswer | null {
  const player = playerById(playerId);
  if (!player) return null;
  const game = GAMES[player.nflTeam];
  return {
    nextMatchup: {
      state: "known",
      value: game ? matchup(game, player.position) : null,
    },
  };
}

function matchup(
  [opponent, rank, pointsAllowed, weeksAway = 0, afterBye = false]: Game,
  position: string,
): NextMatchup {
  return {
    week: MOCK_NFL_WEEK + weeksAway,
    weeksAway,
    afterBye,
    defense: {
      opponent,
      rank,
      pointsAllowed,
      averagePointsAllowed: AVERAGE[position],
    },
  };
}
