// Defense ranks on the ESPN league's roster rows and matchup starters; Sleeper leagues have none.
import type { Player } from "@/types/dtos";

/** Each NFL team's opponent this week, and that defense's rank by position. */
const OPPONENTS: Record<string, [opponent: string, rank: number]> = {
  BAL: ["CLE", 2],
  CIN: ["PIT", 3],
  DET: ["DAL", 28],
  KC: ["LV", 21],
  MIN: ["JAX", 11],
  NYJ: ["NE", 13],
  SF: ["WAS", 32],
};

/** A player with their opponent's rank; a bye or a team with no game is a known none. */
export function withDefense<P extends Pick<Player, "nflTeam">>(
  player: P,
  onBye: boolean,
): P & Pick<Player, "opponentDefense"> {
  const game = onBye ? undefined : OPPONENTS[player.nflTeam];
  return {
    ...player,
    opponentDefense: {
      state: "known",
      value: game ? { opponent: game[0], rank: game[1] } : null,
    },
  };
}
