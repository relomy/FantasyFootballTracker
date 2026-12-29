// Defense ranks on the ESPN league's roster rows and matchup starters; Sleeper leagues have none.
import type { Player } from "@/types/dtos";

/** The average across defenses of the points a game allowed to each position. */
export const AVERAGE: Record<string, number> = {
  QB: 16,
  RB: 22.9,
  WR: 33.9,
  TE: 12.8,
};

/** Each NFL team's opponent this week, that defense's rank, and the points it allows. */
export const OPPONENTS: Record<
  string,
  [opponent: string, rank: number, pointsAllowed: number]
> = {
  BAL: ["CLE", 2, 9.9],
  CIN: ["PIT", 3, 11.9],
  DET: ["DAL", 28, 27.4],
  KC: ["LV", 21, 17.8],
  MIN: ["JAX", 11, 33.6],
  NYJ: ["NE", 13, 31.2],
  SF: ["WAS", 32, 17.6],
};

/** A player with their opponent's rank; a bye or a team with no game is a known none. */
export function withDefense<P extends Pick<Player, "nflTeam" | "position">>(
  player: P,
  onBye: boolean,
): P & Pick<Player, "opponentDefense"> {
  const game = onBye ? undefined : OPPONENTS[player.nflTeam];
  return {
    ...player,
    opponentDefense: {
      state: "known",
      value: game
        ? {
            opponent: game[0],
            rank: game[1],
            pointsAllowed: game[2],
            averagePointsAllowed: AVERAGE[player.position],
          }
        : null,
    },
  };
}
