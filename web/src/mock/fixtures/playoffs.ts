// GET /api/leagues/{provider}/{leagueId}/playoffs. Office Gridiron's six-team bracket at three
// moments; the mock API serves the semifinals. Sleeper leagues send no bracket. Invented teams.
import type {
  PlayoffBracket,
  PlayoffGame,
  Playoffs,
  PlayoffSpot,
  PlayoffStatus,
} from "@/types/dtos";

const TEAMS = {
  1: ["e3", "Spreadsheet Squad"],
  2: ["e4", "Standup Skippers"],
  3: ["e2", "Break Room Ballers"],
  4: ["e5", "Reply All Raiders"],
  5: ["e1", "Cubicle Kings"],
  6: ["e6", "Printer Jam Legends"],
} as const;

type Seed = keyof typeof TEAMS;

const team = (seed: Seed, score: number | null = null): PlayoffSpot => ({
  kind: "team",
  teamId: TEAMS[seed][0],
  name: TEAMS[seed][1],
  seed,
  score,
});

const awaited = (
  outcome: "winner" | "loser",
  a: Seed,
  b: Seed,
): PlayoffSpot => ({ kind: "awaited", outcome, seeds: [a, b] });

const game = (
  id: string,
  week: number,
  status: PlayoffStatus,
  spots: PlayoffSpot[],
  extra: Partial<PlayoffGame> = {},
): PlayoffGame => ({
  id,
  weeks: [week],
  status,
  thisWeek: false,
  place: null,
  spots,
  winnerTeamId: null,
  from: [],
  ...extra,
});

const won = (seed: Seed): Partial<PlayoffGame> => ({
  winnerTeamId: TEAMS[seed][0],
});

const firstRound = {
  weeks: [15],
  status: "final",
  games: [
    game("r1g1", 15, "final", [team(1)]),
    game("r1g2", 15, "final", [team(4, 107.34), team(5, 141.02)], won(5)),
    game("r1g3", 15, "final", [team(3, 118.6), team(6, 132.48)], won(6)),
    game("r1g4", 15, "final", [team(2)]),
  ],
} satisfies PlayoffBracket["rounds"][number];

const semifinalFrom = [
  { from: ["r1g1", "r1g2"] },
  { from: ["r1g3", "r1g4"] },
] as const;
const finalFrom = ["r2g1", "r2g2"];

const semifinal = (
  id: "r2g1" | "r2g2",
  status: PlayoffStatus,
  spots: PlayoffSpot[],
  extra: Partial<PlayoffGame> = {},
): PlayoffGame =>
  game(id, 16, status, spots, {
    thisWeek: status === "live",
    from: [...semifinalFrom[id === "r2g1" ? 0 : 1].from],
    ...extra,
  });

const fifthPlaceRound1 = (
  status: PlayoffStatus,
  extra: Partial<PlayoffGame> = {},
): PlayoffGame =>
  game("p1", 16, status, [team(3, 101.9), team(4, 88.14)], {
    thisWeek: status === "live",
    ...extra,
  });

export const semifinalsLive: Playoffs = {
  bracket: {
    rounds: [
      firstRound,
      {
        weeks: [16],
        status: "live",
        games: [
          semifinal("r2g1", "live", [team(1, 78.94), team(5, 96.5)]),
          semifinal("r2g2", "live", [team(6, 104.3), team(2, 88.72)]),
        ],
      },
      {
        weeks: [17],
        status: "upcoming",
        games: [
          game(
            "r3g1",
            17,
            "upcoming",
            [awaited("winner", 1, 5), awaited("winner", 2, 6)],
            { from: finalFrom },
          ),
        ],
      },
    ],
    placementGames: [
      fifthPlaceRound1("live"),
      game(
        "p2",
        17,
        "upcoming",
        [awaited("loser", 1, 5), awaited("loser", 2, 6)],
        { place: 3 },
      ),
    ],
  },
};

const playedSemifinals = {
  weeks: [16],
  status: "final",
  games: [
    semifinal("r2g1", "final", [team(1, 109.2), team(5, 133.76)], won(5)),
    semifinal("r2g2", "final", [team(6, 121.04), team(2, 140.3)], won(2)),
  ],
} satisfies PlayoffBracket["rounds"][number];

/** Week 17 before kickoff: both finals are set and nothing has a score. */
export const finalSet: Playoffs = {
  bracket: {
    rounds: [
      firstRound,
      playedSemifinals,
      {
        weeks: [17],
        status: "upcoming",
        games: [
          game("r3g1", 17, "upcoming", [team(5), team(2)], {
            thisWeek: true,
            from: finalFrom,
          }),
        ],
      },
    ],
    placementGames: [
      fifthPlaceRound1("final", won(3)),
      game("p2", 17, "upcoming", [team(1), team(6)], {
        place: 3,
        thisWeek: true,
      }),
    ],
  },
};

export const championDecided: Playoffs = {
  bracket: {
    rounds: [
      firstRound,
      playedSemifinals,
      {
        weeks: [17],
        status: "final",
        games: [
          game("r3g1", 17, "final", [team(5, 151.88), team(2, 127.4)], {
            from: finalFrom,
            ...won(5),
          }),
        ],
      },
    ],
    placementGames: [
      fifthPlaceRound1("final", won(3)),
      game("p2", 17, "final", [team(1, 119.06), team(6, 97.5)], {
        place: 3,
        ...won(1),
      }),
    ],
  },
};

/** The playoffs of a configured league; null when the league is not one. */
export function playoffsFor(
  provider: string,
  leagueId: string,
): Playoffs | null {
  if (leagueId === "mock-espn-1") return semifinalsLive;
  return provider === "sleeper" ? { bracket: null } : null;
}
