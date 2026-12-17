// GET /api/players/{id} and GET /api/players/suggest. Synthetic names; NFL team codes are public.
import type {
  ByeReason,
  Checked,
  InjuryReason,
  Player,
  PlayerDetail,
} from "@/types/dtos";

/** The instant the fixtures describe; browser checks pin the page clock to it (a Wednesday). */
export const MOCK_NOW = "2026-11-04T15:00:00Z";

/** The NFL week the fixtures describe (the week of MOCK_NOW); a player on a bye is idle in it. */
export const MOCK_NFL_WEEK = 9;

const known = (value: number): Checked<number | null, ByeReason> => ({
  state: "known",
  value,
});

const p = (
  playerId: string,
  fullName: string,
  position: string,
  nflTeam: string,
  extra: Partial<PlayerDetail> = {},
): PlayerDetail => ({
  playerId,
  fullName,
  position,
  nflTeam,
  searchRank: null,
  injuryStatus: null,
  byeWeek: known(7),
  age: 26,
  yearsExperience: 4,
  ...extra,
});

/** Every player the mock API knows. Injured players cover the warn and serious tones. */
export const players: PlayerDetail[] = [
  p("m-101", "Avery Stone", "QB", "KC", { searchRank: 12, age: 29 }),
  p("m-102", "Dante Morrow", "QB", "BUF", { searchRank: 30 }),
  p("m-103", "Silas Grant", "QB", "CIN", { yearsExperience: 0, age: 22 }),
  p("m-201", "Marcus Reed", "RB", "DET", { searchRank: 8 }),
  p("m-202", "Theo Vance", "RB", "ATL", {
    injuryStatus: "Q",
    byeWeek: known(12),
  }),
  p("m-203", "Jonah Pike", "RB", "MIA", { byeWeek: known(MOCK_NFL_WEEK) }),
  p("m-204", "Rico Alvarez", "RB", "SEA", { injuryStatus: "O" }),
  p("m-301", "Jalen Brooks", "WR", "LAR", {
    injuryStatus: "Q",
    searchRank: 41,
    byeWeek: known(8),
    age: 24,
    yearsExperience: 2,
  }),
  p("m-302", "Calvin Hart", "WR", "MIN"),
  p("m-303", "Owen Fischer", "WR", "PHI", { injuryStatus: "IR" }),
  p("m-304", "Darius Cole", "WR", "NYJ", {
    yearsExperience: 1,
    byeWeek: known(MOCK_NFL_WEEK),
  }),
  p("m-305", "Miles Booker", "WR", "DAL"),
  p("m-306", "Nolan Price", "WR", "GB", { yearsExperience: 0, age: 21 }),
  p("m-307", "Kai Mercer", "WR", "HOU"),
  // A team the schedule does not list: the bye week cannot be determined.
  p("m-401", "Grant Holloway", "TE", "BAL", {
    byeWeek: { state: "unknown", reason: "teamUnmatched" },
  }),
  p("m-402", "Ezra Quinn", "TE", "SF", { injuryStatus: "D" }),
  p("m-501", "Felix Romero", "K", "DEN", { age: 31, yearsExperience: 9 }),
];

/** A roster row's bye flag: the bye week compared with this week, or the bye week's own unknown. */
export function byeThisWeekOf(d: PlayerDetail): Checked<boolean, ByeReason> {
  const bye = d.byeWeek;
  if (bye?.state === "unknown") return bye;
  return { state: "known", value: bye?.value === MOCK_NFL_WEEK };
}

/** Roster players whose injury status the mock catalog could not be read for: the unknown case. */
const INJURY_UNREADABLE: ReadonlySet<string> = new Set(["m-501"]);

/** A roster row's injury status: the catalog's code (null when none), or unknown (read failed). */
export const injuryOnRoster = (
  d: PlayerDetail,
): Checked<string | null, InjuryReason> =>
  INJURY_UNREADABLE.has(d.playerId)
    ? { state: "unknown", reason: "readFailed" }
    : { state: "known", value: d.injuryStatus ?? null };

/** The search-result shape of a player (GET /api/players/suggest). */
export const lite = (d: PlayerDetail): Player => ({
  playerId: d.playerId,
  fullName: d.fullName,
  position: d.position,
  nflTeam: d.nflTeam,
  injuryStatus: d.injuryStatus ?? null,
});

export function playerById(id: string): PlayerDetail | null {
  return players.find((x) => x.playerId === id) ?? null;
}

/** Like playerById, for ids the fixtures themselves reference: a typo fails loudly. */
export function fixturePlayer(id: string): PlayerDetail {
  const found = playerById(id);
  if (!found) throw new Error(`Mock fixtures reference unknown player ${id}`);
  return found;
}

/** An injured player who is on waivers in one league: the one the screenshots feature. */
export const featuredPlayer = fixturePlayer("m-301");

/** Name matches for a query, case-insensitive, at most `limit`. */
export function suggest(q: string, limit: number): Player[] {
  const needle = q.trim().toLowerCase();
  if (needle.length < 2) return [];
  return players
    .filter((x) => x.fullName.toLowerCase().includes(needle))
    .slice(0, limit)
    .map(lite);
}
