// GET /api/waiver-ranks. Invented ranks covering every League availability; RB3 is unmatched, RB4
// is rostered in every league and the RB list is cut short. TE could not be read and DST is not
// out. Verdicts derive from the same rosters as the other fixtures.
import type {
  ReadyWaiverRanking,
  ReadyWaiverRanks,
  WaiverRankEntry,
} from "@/types/dtos";
import { ownershipFor, summaryFor } from "./ownership";
import { MOCK_NFL_WEEK, MOCK_NOW, fixturePlayer } from "./players";

// GLOSSARY "Ownership headline": never Owned while a league is Unknown, which summaryFor misses.
function headlineOf(playerId: string) {
  const { headline, unavailableLeagues } = summaryFor(playerId);
  return headline === "owned" && unavailableLeagues > 0
    ? "ownedInSome"
    : headline;
}

const entry = (
  playerId: string,
  waiverRank: string,
  expertNote?: string,
): WaiverRankEntry => ({
  player: fixturePlayer(playerId),
  waiverRank,
  expertNote,
  playerPageUrl: `https://www.fantasypros.com/nfl/players/mock-${playerId}.php`,
  leagues: (ownershipFor(playerId)?.ownerships ?? []).map((o) => ({
    provider: o.provider,
    leagueId: o.leagueId,
    leagueName: o.leagueName ?? o.leagueId,
    leagueAvailability: o.leagueAvailability,
  })),
  ownershipHeadline: headlineOf(playerId),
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

const ranking = (
  position: string,
  entries: WaiverRankEntry[],
  totalRanked = entries.length,
): ReadyWaiverRanking => ({
  position,
  state: "ready",
  isStale: false,
  totalRanked,
  entries,
});

export const waiverRanks: ReadyWaiverRanks = {
  state: "ready",
  week: MOCK_NFL_WEEK,
  lastUpdatedUtc: MOCK_NOW,
  isStale: false,
  positions: [
    ranking("QB", [entry("m-103", "QB1")]),
    ranking(
      "RB",
      [
        entry("m-203", "RB1", "Invented note: a mock back with a bigger role."),
        entry("m-202", "RB2"),
        unmatched("Remy Offbook", 3),
        entry("m-201", "RB4"),
      ],
      12,
    ),
    ranking("WR", [entry("m-306", "WR1"), entry("m-305", "WR2")]),
    { position: "TE", state: "unavailable" },
    { position: "DST", state: "notPublished" },
  ],
};
