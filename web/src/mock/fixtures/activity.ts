// GET /api/leagues/{provider}/{leagueId}/activity. Synthetic moves, newest first, around MOCK_NOW
// (a Wednesday). Maple Street covers every type, a pending move and a trade with picks.
import type {
  ActivityEntry,
  ActivityMove,
  ActivityType,
  Player,
} from "@/types/dtos";
import type { MockLeagueId } from "./leagues.ts";
import { fixturePlayer, lite } from "./players.ts";

type Side = { teamId: string; name: string };

const prophets: Side = { teamId: "t1", name: "Pigskin Prophets" };
const fourth: Side = { teamId: "t2", name: "Fourth and Long" };
const rebels: Side = { teamId: "t3", name: "Red Zone Rebels" };
const cubicle: Side = { teamId: "e1", name: "Cubicle Kings" };
const ballers: Side = { teamId: "e2", name: "Break Room Ballers" };

const move = (
  kind: ActivityMove["kind"],
  playerId: string,
  to: Side,
  from?: Side,
): ActivityMove => {
  const player: Player = lite(fixturePlayer(playerId));
  return {
    kind,
    player,
    teamId: to.teamId,
    teamName: to.name,
    fromTeamId: from?.teamId ?? null,
  };
};

const entry = (
  id: string,
  at: string,
  type: ActivityType,
  moves: ActivityMove[],
  extra: Partial<ActivityEntry> = {},
): ActivityEntry => ({
  id,
  at,
  type,
  status: "complete",
  moves,
  ...extra,
});

/** Recent activity per league; Harbor League has none. */
export const activity: Record<MockLeagueId, ActivityEntry[]> = {
  "mock-sl-1": [
    entry(
      "mock-a1",
      "2026-11-04T13:10:00Z",
      "waiverClaim",
      [move("add", "m-204", rebels), move("drop", "m-307", rebels)],
      { status: "pending" },
    ),
    entry("mock-a2", "2026-11-04T12:05:00Z", "freeAgentAdd", [
      move("add", "m-305", fourth),
    ]),
    entry(
      "mock-a3",
      "2026-11-03T20:30:00Z",
      "trade",
      [
        move("add", "m-203", prophets, rebels),
        move("add", "m-306", rebels, prophets),
      ],
      {
        picks: [{ season: 2027, round: 2, fromTeamId: "t1", toTeamId: "t3" }],
      },
    ),
    entry("mock-a4", "2026-11-03T09:15:00Z", "drop", [
      move("drop", "m-402", fourth),
    ]),
    entry("mock-a5", "2026-11-02T18:00:00Z", "commissioner", [
      move("add", "m-501", rebels),
    ]),
    entry(
      "mock-a6",
      "2026-11-02T08:00:00Z",
      "waiverClaim",
      [move("add", "m-302", prophets), move("drop", "m-101", prophets)],
      { bidAmount: 12 },
    ),
    entry(
      "mock-a7",
      "2026-11-02T08:00:00Z",
      "waiverClaim",
      [move("add", "m-304", rebels)],
      { bidAmount: 4 },
    ),
    entry("mock-a8", "2026-10-31T16:20:00Z", "freeAgentAdd", [
      move("add", "m-401", prophets),
    ]),
    entry("mock-a9", "2026-10-30T11:45:00Z", "drop", [
      move("drop", "m-305", fourth),
    ]),
    entry("mock-a10", "2026-10-29T10:30:00Z", "freeAgentAdd", [
      move("add", "m-102", rebels),
    ]),
  ],
  "mock-sl-2": [],
  "mock-espn-1": [
    entry("mock-e1", "2026-11-03T14:00:00Z", "freeAgentAdd", [
      move("add", "m-402", cubicle),
    ]),
    entry("mock-e2", "2026-11-02T09:30:00Z", "drop", [
      move("drop", "m-305", ballers),
    ]),
  ],
};

const isMockLeague = (id: string): id is MockLeagueId => id in activity;

/** The activity feed for a configured league id; null when it is not one. */
export function activityFor(leagueId: string): ActivityEntry[] | null {
  return isMockLeague(leagueId) ? activity[leagueId] : null;
}
