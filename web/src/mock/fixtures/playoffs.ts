// GET /api/leagues/{provider}/{leagueId}/playoffs. Office Gridiron's six-team bracket at three
// moments; the mock API serves the semifinals. The two Sleeper leagues send the same semifinals
// under their own teams, the second without seeds. Invented teams.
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

const awaited = (outcome: "winner" | "loser", gameId: string): PlayoffSpot => ({
  kind: "awaited",
  outcome,
  gameId,
});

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
            [awaited("winner", "r2g1"), awaited("winner", "r2g2")],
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
        [awaited("loser", "r2g1"), awaited("loser", "r2g2")],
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

type Side = readonly [teamId: string, name: string];

// The semifinals with each seed's team replaced, `sides` in seed order.
function playedBy(sides: readonly Side[], seeded: boolean): Playoffs {
  const sideOf = (spot: Extract<PlayoffSpot, { kind: "team" }>) =>
    sides[(spot.seed ?? 1) - 1] ?? [spot.teamId, spot.name];
  const copy = structuredClone(semifinalsLive);
  const { rounds = [], placementGames = [] } = copy.bracket ?? {};
  for (const played of [...rounds.flatMap((r) => r.games), ...placementGames]) {
    for (const spot of played.spots) {
      if (spot.kind !== "team") continue;
      const [teamId, name] = sideOf(spot);
      if (played.winnerTeamId === spot.teamId) played.winnerTeamId = teamId;
      Object.assign(spot, { teamId, name, seed: seeded ? spot.seed : null });
    }
  }
  return copy;
}

const BY_LEAGUE: Record<string, Playoffs> = {
  "espn/mock-espn-1": semifinalsLive,
  "sleeper/mock-sl-1": playedBy(
    [
      ["t2", "Fourth and Long"],
      ["t4", "Punt Intended"],
      ["t3", "Red Zone Rebels"],
      ["t5", "Waiver Wire Wolves"],
      ["t1", "Pigskin Prophets"],
      ["t6", "Two Minute Drillers"],
    ],
    true,
  ),
  "sleeper/mock-sl-2": playedBy(
    [
      ["h1", "Harbor Hawks"],
      ["h2", "Dockside Dogs"],
      ["h3", "Tidewater Titans"],
      ["h4", "Lighthouse Lineup"],
      ["h5", "Anchor Management"],
      ["h6", "Breakwater Blitz"],
    ],
    false,
  ),
};

/** The playoffs of a configured league; null when the league is not one. */
export function playoffsFor(
  provider: string,
  leagueId: string,
): Playoffs | null {
  return BY_LEAGUE[`${provider}/${leagueId}`] ?? null;
}
