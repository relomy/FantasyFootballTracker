// Invented leagues, rosters and Waiver ranks for the Market Waiver ranks tests.
import { render } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "@/pages/TrendingPlayersPage";
import type {
  ExpertPanel,
  LeagueAvailability,
  ReadyWaiverRanks,
  Roster,
  WaiverRankEntry,
  WaiverRanking,
} from "@/types/dtos";

const league = (leagueId: string, name: string) => ({
  provider: "sleeper",
  leagueId,
  name,
  season: 2026,
});

export const LEAGUES = [
  league("L1", "Alpha League"),
  league("L2", "Beta Bros"),
  league("L3", "Cedar Club"),
];

/** Each league's roster: the user's team holds `mine`, so it is the Viewing-as team. */
export const rosterWith = (leagueId: string, mine: string[]): Roster => ({
  leagueId,
  teams: [
    {
      team: {
        teamId: "t1",
        name: "Invented Team",
        owner: "Me",
        ownedByMe: true,
      },
      players: mine.map((playerId) => ({
        playerId,
        fullName: playerId,
        position: "RB",
        nflTeam: "SF",
      })),
    },
  ],
});

export const free: LeagueAvailability = { state: "freeAgent" };
export const taken: LeagueAvailability = { state: "owned" };
export const noSlot: LeagueAvailability = { state: "noRosterSlot" };
export const waivers: LeagueAvailability = {
  state: "onWaivers",
  waiverClearsAt: "2026-12-09T12:00:00Z",
};
export const unchecked: LeagueAvailability = {
  state: "unknown",
  reason: "unavailableLeague",
};

const verdicts = (availability: LeagueAvailability[]) =>
  availability.map((leagueAvailability, i) => ({
    provider: "sleeper",
    leagueId: `L${i + 1}`,
    leagueName: `L${i + 1}`,
    leagueAvailability,
  }));

/** `availability` is per league, in LEAGUES order. */
export const entry = (
  waiverRank: string,
  fullName: string,
  availability: LeagueAvailability[] = [],
  injuryStatus: string | null = null,
): WaiverRankEntry => ({
  player: {
    playerId: fullName,
    fullName,
    position: waiverRank.replace(/\d+$/, ""),
    nflTeam: "SF",
    injuryStatus,
  },
  waiverRank,
  leagues: verdicts(availability),
  ownershipHeadline: "unowned",
});

export const unmatched = (
  waiverRank: string,
  fullName: string,
): WaiverRankEntry => ({
  unmatched: { fullName, position: "RB", nflTeam: "SF" },
  waiverRank,
  leagues: verdicts(
    LEAGUES.map(() => ({ state: "unknown", reason: "unmatchedPlayer" })),
  ),
  ownershipHeadline: "unknown",
});

export const ranking = (
  position: string,
  entries: WaiverRankEntry[],
  extra: { isStale?: boolean; totalRanked?: number } = {},
): WaiverRanking => ({
  position,
  state: "ready",
  isStale: extra.isStale ?? false,
  totalRanked: extra.totalRanked ?? entries.length,
  entries,
});

export const ready = (
  positions: WaiverRanking[],
  extra: Partial<ReadyWaiverRanks> = {},
): ReadyWaiverRanks => ({
  panel: "fantasyFootballers",
  state: "ready",
  week: 13,
  lastUpdatedUtc: "2026-12-05T18:10:00Z",
  isStale: false,
  positions,
  ...extra,
});

export const otherPanel = (panel: ExpertPanel): ExpertPanel =>
  panel === "fantasyPros" ? "fantasyFootballers" : "fantasyPros";

export function renderMarket() {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <TrendingPlayersPage />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}
