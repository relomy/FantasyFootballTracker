// GET /api/leagues/{provider}/{leagueId}/roster. Synthetic teams and owners.
import type { Roster, RosterSlot, Team, TeamWithPlayers } from "@/types/dtos";
import { withDefense } from "./defense.ts";
import type { MockLeagueId } from "./leagues.ts";
import {
  byeThisWeekOf,
  fixturePlayer,
  injuryOnRoster,
  lite,
} from "./players.ts";

/** The teams a configured identity matches: one in Maple Street, one in Office Gridiron. */
const MINE_TEAM_IDS: ReadonlySet<string> = new Set(["t1", "e1"]);

/** Whether a team is the owned-by-me team; the one place the fixtures decide it. */
export const isMineTeam = (teamId: string): boolean =>
  MINE_TEAM_IDS.has(teamId);

const team = (
  teamId: string,
  name: string,
  owner: string,
  playerIds: string[],
  // Players not listed are starters.
  slots: Record<string, RosterSlot> = {},
): TeamWithPlayers => ({
  team: { teamId, name, owner, ownedByMe: isMineTeam(teamId) },
  // Roster rows also carry checked injury status and say whether the player's team is on its bye this week.
  players: playerIds.map((id) => {
    const player = fixturePlayer(id);
    return {
      ...lite(player),
      injuryStatus: injuryOnRoster(player),
      byeThisWeek: byeThisWeekOf(player),
      slot: slots[id] ?? "starter",
    };
  }),
});

const withStandings = (
  entry: TeamWithPlayers,
  standings: Pick<Team, "wins" | "losses" | "ties" | "pointsFor">,
): TeamWithPlayers => ({ ...entry, team: { ...entry.team, ...standings } });

/** A team of the ESPN league, whose rows also carry Defense ranks. */
const espnTeam = (...args: Parameters<typeof team>): TeamWithPlayers => {
  const entry = team(...args);
  return {
    ...entry,
    players: entry.players.map((p) =>
      withDefense(p, p.byeThisWeek?.state === "known" && p.byeThisWeek.value),
    ),
  };
};

/**
 * Teams per league. Maple Street and Office Gridiron mark one team owned-by-me, so it is
 * preselected; Harbor League marks none, so My team asks the user to pick.
 */
export const rosters: Record<MockLeagueId, TeamWithPlayers[]> = {
  "mock-sl-1": [
    withStandings(
      team(
        "t1",
        "Pigskin Prophets",
        "casey_m",
        [
          "m-101",
          "m-202",
          "m-203",
          "m-302",
          "m-303",
          "m-304",
          "m-401",
          "m-501",
        ],
        {
          "m-302": "bench",
          "m-303": "reserve",
          "m-401": "bench",
          "m-501": "bench",
        },
      ),
      { wins: 3, losses: 8, ties: 0, pointsFor: 987.2 },
    ),
    withStandings(
      team(
        "t2",
        "Fourth and Long",
        "jordan_k",
        ["m-102", "m-201", "m-305", "m-402"],
        { "m-305": "bench" },
      ),
      { wins: 8, losses: 3, ties: 0, pointsFor: 1090 },
    ),
    withStandings(team("t3", "Red Zone Rebels", "sam_t", ["m-103", "m-204"]), {
      wins: 7,
      losses: 3,
      ties: 1,
      pointsFor: 1141.5,
    }),
  ],
  "mock-sl-2": [
    team("h1", "Harbor Hawks", "alex_r", ["m-301", "m-101", "m-204"]),
    team("h2", "Dockside Dogs", "morgan_l", ["m-102", "m-201", "m-401"]),
    team("h3", "Tidewater Titans", "jamie_w", ["m-103", "m-302", "m-305"], {
      "m-302": "reserve",
    }),
  ],
  "mock-espn-1": [
    espnTeam("e1", "Cubicle Kings", "casey_m", [
      "m-103",
      "m-201",
      "m-302",
      "m-304",
      "m-402",
    ]),
    espnTeam("e2", "Break Room Ballers", "pat_d", ["m-101", "m-305", "m-401"], {
      "m-305": "reserve",
    }),
    espnTeam("e3", "Spreadsheet Squad", "lee_c", [
      "m-102",
      "m-204",
      "m-303",
      "m-501",
    ]),
  ],
};

const isMockLeague = (id: string): id is MockLeagueId => id in rosters;

/** The roster response for a configured league id; null when it is not one. */
export function rosterFor(leagueId: string): Roster | null {
  return isMockLeague(leagueId) ? { leagueId, teams: rosters[leagueId] } : null;
}
