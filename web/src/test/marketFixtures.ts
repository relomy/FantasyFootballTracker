import type {
  AvailableLeagueRef,
  OwnershipSummary,
  PlayerDetail,
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

const leagueRef = (leagueId: string, leagueName: string) => ({
  provider: "sleeper",
  leagueId,
  leagueName,
});

export const freeIn = (
  leagueId: string,
  leagueName: string,
): AvailableLeagueRef => ({
  ...leagueRef(leagueId, leagueName),
  state: "freeAgent",
});

export const onWaiversIn = (
  leagueId: string,
  leagueName: string,
  waiverClearsAt?: string,
): AvailableLeagueRef => ({
  ...leagueRef(leagueId, leagueName),
  state: "onWaivers",
  waiverClearsAt,
});

export const ownedIn = (
  leagueId: string,
  leagueName: string,
  teamId: string | null = null,
) => ({
  ...leagueRef(leagueId, leagueName),
  teamName: null,
  teamId,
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
  headline: "unowned",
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
