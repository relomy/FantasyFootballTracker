// GET /api/waiver-ranks. Invented ranks covering every League availability; RB4 is rostered in
// every league. Verdicts derive from the same rosters as the other fixtures.
import type { WaiverRankEntry, WaiverRanks } from "@/types/dtos";
import { ownershipFor, summaryFor } from "./ownership";
import { MOCK_NFL_WEEK, MOCK_NOW, fixturePlayer } from "./players";

const entry = (
  playerId: string,
  rank: number,
  expertNote?: string,
): WaiverRankEntry => ({
  player: fixturePlayer(playerId),
  waiverRank: `RB${rank}`,
  expertNote,
  playerPageUrl: `https://www.fantasypros.com/nfl/players/mock-${playerId}.php`,
  leagues: (ownershipFor(playerId)?.ownerships ?? []).map((o) => ({
    provider: o.provider,
    leagueId: o.leagueId,
    leagueName: o.leagueName ?? o.leagueId,
    leagueAvailability: o.leagueAvailability,
  })),
  ownershipHeadline: summaryFor(playerId).headline,
});

const unmatched = (fullName: string, rank: number): WaiverRankEntry => ({
  unmatched: { fullName, position: "RB", nflTeam: "SF" },
  waiverRank: `RB${rank}`,
  playerPageUrl: `https://www.fantasypros.com/nfl/players/mock-rb${rank}.php`,
  leagues: (ownershipFor("m-203")?.ownerships ?? []).map((o) => ({
    provider: o.provider,
    leagueId: o.leagueId,
    leagueName: o.leagueName ?? o.leagueId,
    leagueAvailability: { state: "unknown", reason: "unmatchedPlayer" },
  })),
  ownershipHeadline: "unknown",
});

export const waiverRanks: WaiverRanks = {
  state: "ready",
  week: MOCK_NFL_WEEK,
  lastUpdatedUtc: MOCK_NOW,
  positions: [
    {
      position: "RB",
      entries: [
        entry("m-203", 1, "Invented note: a mock back with a bigger role."),
        entry("m-202", 2),
        unmatched("Remy Offbook", 3),
        entry("m-201", 4),
      ],
    },
  ],
};
