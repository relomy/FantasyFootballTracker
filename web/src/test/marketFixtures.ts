import type {
  OwnershipSummary,
  PlayerDetail,
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

export const freeIn = (leagueId: string, leagueName: string) => ({
  provider: "sleeper",
  leagueId,
  leagueName,
});

export const ownedIn = (leagueId: string, leagueName: string) => ({
  ...freeIn(leagueId, leagueName),
  teamName: null,
});

export const makePlayer = (o: Partial<PlayerDetail> = {}): PlayerDetail => ({
  playerId: "p1",
  fullName: "Player One",
  position: "RB",
  nflTeam: "SF",
  ...o,
});

export const makeOwnership = (
  o: Partial<OwnershipSummary> = {},
): OwnershipSummary => ({
  availability: "available",
  ownedLeagues: 0,
  checkedLeagues: 2,
  unavailableLeagues: 0,
  ownedIn: [],
  availableIn: [],
  asOfUtc: null,
  ...o,
});

export const makeTrendingPlayer = (
  o: Partial<TrendingPlayer> = {},
): TrendingPlayer => ({
  player: makePlayer(),
  activityCount: 100,
  ownership: makeOwnership(),
  ...o,
});

export const makeSection = (
  activityType: "add" | "drop",
  items: TrendingPlayer[],
  o: Partial<TrendingSection> = {},
): TrendingSection => ({
  activityType,
  lookbackHours: 24,
  limit: 25,
  items,
  fetchedAtUtc: new Date().toISOString(),
  isStale: false,
  isUnavailable: false,
  isPartial: false,
  omittedCount: 0,
  message: null,
  ...o,
});

export const makeData = (
  adds: TrendingSection,
  drops: TrendingSection,
): TrendingPlayers => ({
  query: { lookbackHours: 24, limit: 25 },
  adds,
  drops,
});
