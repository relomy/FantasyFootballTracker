// Shared fixtures and render helper for the Players page tests.
import { render } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import PlayerSearch from "./PlayerSearch";
import type {
  PlayerDetail,
  PlayerOwnership,
  PlayerOwnershipEntry,
  Roster,
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

export const LEAGUES = [
  { provider: "sleeper", leagueId: "L1", name: "Alpha League", season: 2026 },
  { provider: "sleeper", leagueId: "L2", name: "Beta Squad", season: 2026 },
  { provider: "yahoo", leagueId: "L3", name: "Gamma Gang", season: 2026 },
];

export const player = (id: string, o: Partial<PlayerDetail> = {}) => ({
  playerId: id,
  fullName: `Player ${id}`,
  position: "WR",
  nflTeam: "SF",
  ...o,
});

type Entry = Partial<PlayerOwnershipEntry>;
const entry = (leagueId: string, o: Entry = {}): PlayerOwnershipEntry => ({
  provider: leagueId === "L3" ? "yahoo" : "sleeper",
  leagueId,
  teamId: null,
  ownedByMe: false,
  leagueAvailability: { state: "free" },
  ...o,
});

/** Ownership by league id: free unless an override says otherwise. */
export function ownership(
  id: string,
  over: Record<string, Entry>,
): PlayerOwnership {
  return {
    playerId: id,
    fullName: `Player ${id}`,
    ownerships: ["L1", "L2", "L3"].map((l) => entry(l, over[l])),
  };
}

/** Owned by team "t" unless overridden; `mine` sets the entry's own ownedByMe flag. */
export const owned = (teamName: string, mine = false): Entry => ({
  teamId: "t",
  teamName,
  ownedByMe: mine,
  leagueAvailability: { state: "owned" },
});

/** A league roster with no players; `mine` names the team the server marks owned-by-me. */
export const roster = (
  leagueId: string,
  teamIds: string[],
  mine?: string,
): Roster => ({
  leagueId,
  teams: teamIds.map((teamId) => ({
    team: { teamId, name: teamId, owner: teamId, ownedByMe: teamId === mine },
    players: [],
  })),
});

const section = (
  activityType: "add" | "drop",
  items: TrendingPlayer[],
): TrendingSection => ({
  activityType,
  lookbackHours: 24,
  limit: 25,
  items,
  fetchedAtUtc: null,
  isStale: false,
  isUnavailable: false,
  isPartial: false,
  omittedCount: 0,
  message: null,
});

export const trendingItem = (
  id: string,
  count: number,
  ownership: Partial<TrendingPlayer["ownership"] & object>,
): TrendingPlayer => ({
  player: player(id),
  activityCount: count,
  ownership: {
    availability: "available",
    ownedLeagues: 0,
    checkedLeagues: 3,
    unavailableLeagues: 0,
    ownedIn: [],
    availableIn: [],
    asOfUtc: null,
    ...ownership,
  },
});

export const trending = (
  adds: TrendingPlayer[],
  drops: TrendingPlayer[],
): TrendingPlayers => ({
  query: { lookbackHours: 24, limit: 25 },
  adds: section("add", adds),
  drops: section("drop", drops),
});

export function renderPlayers(url = "/player") {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[url]}>
        <PlayerSearch />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}
