// Mock-data mode's API: maps a GET /api/* request to a fixture response. A path with no
// fixture answers 404 with a problem body naming it, never an empty success.
import type {
  ActivityEntry,
  ConfiguredLeague,
  League,
  Matchup,
  NextMatchupAnswer,
  Player,
  Playoffs,
  PlayerDetail,
  PlayerOwnership,
  ProblemDetails,
  Roster,
  TrendingPlayers,
  WaiverRanks,
} from "@/types/dtos";
import { activityFor } from "./fixtures/activity.ts";
import { configuredLeagues, leagueDetail } from "./fixtures/leagues.ts";
import { matchupFor } from "./fixtures/matchups.ts";
import { nextMatchupFor } from "./fixtures/nextMatchup.ts";
import { ownershipFor } from "./fixtures/ownership.ts";
import { playerById, suggest } from "./fixtures/players.ts";
import { playoffsFor } from "./fixtures/playoffs.ts";
import { rosterFor } from "./fixtures/rosters.ts";
import { trendingFor } from "./fixtures/trending.ts";
import { ffbsWaiverRanks, waiverRanks } from "./fixtures/waiverRanks.ts";

/** The DTO each endpoint answers with: what apiClient.ts reads it as. */
type Wire = {
  leagues: ConfiguredLeague[];
  league: League;
  roster: Roster;
  activity: ActivityEntry[];
  matchup: Matchup;
  nextMatchup: NextMatchupAnswer;
  playoffs: Playoffs;
  suggest: Player[];
  ownership: PlayerOwnership;
  player: PlayerDetail;
  trending: TrendingPlayers;
  waiverRanks: WaiverRanks;
};

export type MockResponse = {
  status: number;
  body: Wire[keyof Wire] | ProblemDetails;
};

const ok = <K extends keyof Wire>(body: Wire[K]): MockResponse => ({
  status: 200,
  body,
});

function problem(status: number, detail: string): MockResponse {
  return { status, body: { title: "Mock API", status, detail } };
}

/** A positive integer query parameter, or the fallback when absent or invalid. */
function intParam(q: URLSearchParams, name: string, fallback: number): number {
  const n = Number(q.get(name));
  return Number.isInteger(n) && n > 0 ? n : fallback;
}

type Route = {
  pattern: RegExp;
  handle: (args: string[], q: URLSearchParams) => MockResponse;
};

/**
 * A route answering with the DTO `K` names. The handler returns that DTO, or null when the
 * fixtures have none (a 404 naming `what`), so a wrong shape fails `tsc`.
 */
function endpoint<K extends keyof Wire>(
  _contract: K,
  pattern: RegExp,
  what: (args: string[]) => string,
  handler: (args: string[], q: URLSearchParams) => Wire[K] | null,
): Route {
  return {
    pattern,
    handle: (args, q) => {
      const body = handler(args, q);
      return body === null
        ? problem(404, `No mock fixture for ${what(args)}`)
        : ok<K>(body);
    },
  };
}

// Order matters: /players/suggest before /players/{id}.
const ROUTES: Route[] = [
  endpoint(
    "leagues",
    /^\/api\/leagues$/,
    () => "leagues",
    // A mutable copy: `configuredLeagues` is a readonly tuple (`as const`), the DTO a mutable array.
    () => [...configuredLeagues],
  ),
  endpoint(
    "league",
    /^\/api\/leagues\/([^/]+)\/([^/]+)$/,
    ([, id = ""]) => `league ${id}`,
    ([p = "", id = ""]) => leagueDetail(p, id),
  ),
  endpoint(
    "roster",
    /^\/api\/leagues\/([^/]+)\/([^/]+)\/roster$/,
    ([, id = ""]) => `roster ${id}`,
    ([, id = ""]) => rosterFor(id),
  ),
  endpoint(
    "activity",
    /^\/api\/leagues\/([^/]+)\/([^/]+)\/activity$/,
    ([, id = ""]) => `activity ${id}`,
    ([, id = ""]) => activityFor(id),
  ),
  endpoint(
    "matchup",
    /^\/api\/leagues\/([^/]+)\/([^/]+)\/matchup$/,
    ([, id = ""]) => `matchup ${id}`,
    ([, id = ""], q) => matchupFor(id, q.get("teamId") ?? ""),
  ),
  endpoint(
    "playoffs",
    /^\/api\/leagues\/([^/]+)\/([^/]+)\/playoffs$/,
    ([, id = ""]) => `playoffs ${id}`,
    ([p = "", id = ""]) => playoffsFor(p, id),
  ),
  endpoint(
    "suggest",
    /^\/api\/players\/suggest$/,
    () => "suggestions",
    (_, q) => suggest(q.get("q") ?? "", intParam(q, "limit", 10)),
  ),
  endpoint(
    "ownership",
    /^\/api\/players\/([^/]+)\/ownership$/,
    ([id = ""]) => `ownership ${id}`,
    ([id = ""]) => ownershipFor(id),
  ),
  endpoint(
    "nextMatchup",
    /^\/api\/players\/([^/]+)\/next-matchup$/,
    ([id = ""]) => `next matchup ${id}`,
    ([id = ""]) => nextMatchupFor(id),
  ),
  endpoint(
    "player",
    /^\/api\/players\/([^/]+)$/,
    ([id = ""]) => `player ${id}`,
    ([id = ""]) => playerById(id),
  ),
  endpoint(
    "trending",
    /^\/api\/trending\/players$/,
    () => "trending",
    (_, q) =>
      trendingFor(intParam(q, "lookbackHours", 24), intParam(q, "limit", 25)),
  ),
  endpoint(
    "waiverRanks",
    /^\/api\/waiver-ranks$/,
    () => "waiver ranks for this panel",
    (_, q) =>
      ({ fantasyPros: waiverRanks, fantasyFootballers: ffbsWaiverRanks })[
        q.get("panel") ?? "fantasyPros"
      ] ?? null,
  ),
];

/** The response for one request; `url` is the path plus query, as the browser sent it. */
export function mockResponse(method: string, url: string): MockResponse {
  const { pathname, searchParams } = new URL(url, "http://mock.invalid");
  if (method !== "GET")
    return problem(405, `Mock API serves GET only, not ${method} ${pathname}`);
  for (const route of ROUTES) {
    const match = route.pattern.exec(pathname);
    if (match)
      return route.handle(match.slice(1).map(decodeURIComponent), searchParams);
  }
  return problem(404, `No mock route for ${pathname}`);
}
