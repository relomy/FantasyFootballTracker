import type {
  LeagueAvailability,
  PlayerDetail,
  TrendingLeague,
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

const answer = (
  leagueId: string,
  leagueName: string,
  leagueAvailability: Exclude<LeagueAvailability, { state: "owned" }>,
): TrendingLeague => ({
  provider: "sleeper",
  leagueId,
  leagueName,
  leagueAvailability,
});

export const freeIn = (leagueId: string, leagueName: string) =>
  answer(leagueId, leagueName, { state: "freeAgent" });

export const onWaiversIn = (
  leagueId: string,
  leagueName: string,
  waiverClearsAt?: string,
) => answer(leagueId, leagueName, { state: "onWaivers", waiverClearsAt });

export const noSlotIn = (leagueId: string, leagueName: string) =>
  answer(leagueId, leagueName, { state: "noRosterSlot" });

export const unknownIn = (leagueId: string, leagueName: string) =>
  answer(leagueId, leagueName, {
    state: "unknown",
    reason: "unavailableLeague",
  });

export const ownedIn = (
  leagueId: string,
  leagueName: string,
  teamId = "t9",
): TrendingLeague => ({
  provider: "sleeper",
  leagueId,
  leagueName,
  leagueAvailability: { state: "owned" },
  teamId,
  teamName: `Team ${teamId}`,
});

export const makePlayer = (o: Partial<PlayerDetail> = {}): PlayerDetail => ({
  playerId: "p1",
  fullName: "Player One",
  position: "RB",
  nflTeam: "SF",
  ...o,
});

export const makeTrendingPlayer = (
  o: Partial<TrendingPlayer> = {},
): TrendingPlayer => ({
  player: makePlayer(),
  activityCount: 100,
  ownership: [noSlotIn("L1", "Alpha League"), noSlotIn("L2", "Beta Bros")],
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
