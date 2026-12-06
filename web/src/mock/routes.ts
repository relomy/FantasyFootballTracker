// Mock-data mode's API: maps a GET /api/* request to a fixture response. A path with no
// fixture answers 404 with a problem body naming it, never an empty success.
import type { ProblemDetails } from "@/types/dtos";
import { configuredLeagues, leagueDetail } from "./fixtures/leagues";
import { ownershipFor } from "./fixtures/ownership";
import { playerById, suggest } from "./fixtures/players";
import { rosterFor, waiversFor } from "./fixtures/rosters";
import { trendingFor } from "./fixtures/trending";

export type MockResponse = { status: number; body: unknown };

const ok = (body: unknown): MockResponse => ({ status: 200, body });

function problem(status: number, detail: string): MockResponse {
  const body: ProblemDetails = { title: "Mock API", status, detail };
  return { status, body };
}

const found = (body: unknown, what: string): MockResponse =>
  body === null ? problem(404, `No mock fixture for ${what}`) : ok(body);

/** A positive integer query parameter, or the fallback when absent or invalid. */
function intParam(q: URLSearchParams, name: string, fallback: number): number {
  const n = Number(q.get(name));
  return Number.isInteger(n) && n > 0 ? n : fallback;
}

type Route = {
  pattern: RegExp;
  handle: (args: string[], q: URLSearchParams) => MockResponse;
};

// Order matters: /players/suggest before /players/{id}.
const ROUTES: Route[] = [
  { pattern: /^\/api\/leagues$/, handle: () => ok(configuredLeagues) },
  {
    pattern: /^\/api\/leagues\/([^/]+)\/([^/]+)$/,
    handle: ([p = "", id = ""]) => found(leagueDetail(p, id), `league ${id}`),
  },
  {
    pattern: /^\/api\/leagues\/([^/]+)\/([^/]+)\/roster$/,
    handle: ([, id = ""]) => found(rosterFor(id), `roster ${id}`),
  },
  {
    pattern: /^\/api\/leagues\/([^/]+)\/([^/]+)\/waivers$/,
    handle: ([, id = ""]) => found(waiversFor(id), `waivers ${id}`),
  },
  {
    pattern: /^\/api\/players\/suggest$/,
    handle: (_, q) => ok(suggest(q.get("q") ?? "", intParam(q, "limit", 10))),
  },
  {
    pattern: /^\/api\/players\/([^/]+)\/ownership$/,
    handle: ([id = ""]) => found(ownershipFor(id), `ownership ${id}`),
  },
  {
    pattern: /^\/api\/players\/([^/]+)$/,
    handle: ([id = ""]) => found(playerById(id), `player ${id}`),
  },
  {
    pattern: /^\/api\/trending\/players$/,
    handle: (_, q) =>
      ok(
        trendingFor(intParam(q, "lookbackHours", 24), intParam(q, "limit", 25)),
      ),
  },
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
