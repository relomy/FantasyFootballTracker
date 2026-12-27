// GET /api/trending/players. Adds cover each Market group: worth a look (free agent and on
// waivers), rostered everywhere, and on the move (no ownership summary).
import type {
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";
import { summaryFor } from "./ownership.ts";
import { MOCK_NOW, fixturePlayer, lite } from "./players.ts";

const item = (
  playerId: string,
  activityCount: number,
  withOwnership = true,
): TrendingPlayer => ({
  player: lite(fixturePlayer(playerId)),
  activityCount,
  ownership: withOwnership ? summaryFor(playerId) : null,
});

const adds: TrendingPlayer[] = [
  item("m-301", 18_400),
  item("m-304", 9_200),
  item("m-306", 3_100),
  item("m-202", 2_600),
  item("m-204", 1_900),
  item("m-307", 1_200, false),
];

// Calvin Hart is on the owned-by-me bench in Maple Street: the drop hint's player.
const drops: TrendingPlayer[] = [
  item("m-303", 12_000),
  item("m-102", 5_400),
  item("m-302", 4_100),
];

const section = (
  activityType: TrendingSection["activityType"],
  items: TrendingPlayer[],
  lookbackHours: number,
  limit: number,
): TrendingSection => ({
  activityType,
  lookbackHours,
  limit,
  items: items.slice(0, limit),
  fetchedAtUtc: MOCK_NOW,
  isStale: false,
  isUnavailable: false,
  isPartial: false,
  omittedCount: 0,
  message: null,
});

/** The same healthy market for any lookback; the query is echoed back. */
export function trendingFor(
  lookbackHours: number,
  limit: number,
): TrendingPlayers {
  return {
    query: { lookbackHours, limit },
    adds: section("add", adds, lookbackHours, limit),
    drops: section("drop", drops, lookbackHours, limit),
  };
}
