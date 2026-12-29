import { apiBase } from "@/lib/env";
import type {
  Roster,
  League,
  ConfiguredLeague,
  ActivityEntry,
  Matchup,
  Playoffs,
  ProblemDetails,
  Player,
  PlayerOwnership,
  NextMatchupAnswer,
  PlayerDetail,
  TrendingPlayers,
  WaiverRanks,
  ExpertPanel,
} from "@/types/dtos";

/** List configured leagues (picker source), enriched with name/season. */
export async function getLeagues(
  signal?: AbortSignal,
): Promise<ConfiguredLeague[]> {
  return getJson<ConfiguredLeague[]>(`/api/leagues`, signal);
}

export async function getRosters(
  provider: string,
  leagueId: string,
  signal?: AbortSignal,
): Promise<Roster> {
  return getJson<Roster>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId,
    )}/roster`,
    signal,
  );
}

/** The league's Recent activity for the last `weeks` NFL weeks, newest first. */
export async function getActivity(
  provider: string,
  leagueId: string,
  weeks = 2,
  signal?: AbortSignal,
): Promise<ActivityEntry[]> {
  return getJson<ActivityEntry[]>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId,
    )}/activity?weeks=${encodeURIComponent(weeks)}`,
    signal,
  );
}

/** The team's opponent for the current matchup week. */
export async function getMatchup(
  provider: string,
  leagueId: string,
  teamId: string,
  signal?: AbortSignal,
): Promise<Matchup> {
  return getJson<Matchup>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId,
    )}/matchup?teamId=${encodeURIComponent(teamId)}`,
    signal,
  );
}

/** The league's playoff bracket and placement games. */
export async function getPlayoffs(
  provider: string,
  leagueId: string,
  signal?: AbortSignal,
): Promise<Playoffs> {
  return getJson<Playoffs>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId,
    )}/playoffs`,
    signal,
  );
}

export type HttpError = {
  status: number;
  problem?: ProblemDetails;
  message: string;
};

function buildUrl(path: string): string {
  const base = apiBase(); // '' or 'https://...'
  return `${base}${path}`;
}

/** The one place a response body is trusted as `T`; `Response.json()` is untyped. */
function readJson<T>(res: Response): Promise<T> {
  return res.json();
}

async function parseProblem(
  res: Response,
): Promise<ProblemDetails | undefined> {
  // Accept both application/json and application/problem+json (or anything with "json")
  const ct = res.headers.get("content-type") || "";
  if (ct.includes("json")) {
    try {
      return await readJson<ProblemDetails>(res);
    } catch {
      // ignore invalid JSON
    }
  } else {
    // Some proxies strip content-type on errors; try anyway without crashing
    try {
      return await readJson<ProblemDetails>(res.clone());
    } catch {
      // ignore
    }
  }
  return undefined;
}

async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const url = buildUrl(path);
  const res = await fetch(url, { method: "GET", signal });

  if (!res.ok) {
    const problem = await parseProblem(res);
    const err: HttpError = {
      status: res.status,
      problem,
      message:
        (problem?.title && problem?.detail
          ? `${problem.title} — ${problem.detail}`
          : problem?.title || problem?.detail) ||
        res.statusText ||
        "Request failed",
    };
    throw err;
  }

  return readJson<T>(res);
}

/** Fetch league details */
export async function getLeague(
  provider: string,
  leagueId: string,
  signal?: AbortSignal,
): Promise<League> {
  return getJson<League>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId,
    )}`,
    signal,
  );
}

export type PlayerSuggest = Player; // same shape as your Player type

/** server-side suggest from cached snapshot */
export async function suggestPlayers(
  q: string,
  limit = 10,
  signal?: AbortSignal,
): Promise<PlayerSuggest[]> {
  const qs = new URLSearchParams({ q, limit: String(limit) }).toString();
  return getJson<PlayerSuggest[]>(`/api/players/suggest?${qs}`, signal);
}

/** full player detail by id (Tier-0 + Tier-1) */
export async function getPlayer(
  playerId: string,
  signal?: AbortSignal,
): Promise<PlayerDetail> {
  return getJson<PlayerDetail>(
    `/api/players/${encodeURIComponent(playerId)}`,
    signal,
  );
}

/** who the player's NFL team plays next */
export async function getNextMatchup(
  playerId: string,
  signal?: AbortSignal,
): Promise<NextMatchupAnswer> {
  return getJson<NextMatchupAnswer>(
    `/api/players/${encodeURIComponent(playerId)}/next-matchup`,
    signal,
  );
}

/** ownership across configured leagues/providers */
export async function getOwnership(
  playerId: string,
  signal?: AbortSignal,
): Promise<PlayerOwnership> {
  return getJson<PlayerOwnership>(
    `/api/players/${encodeURIComponent(playerId)}/ownership`,
    signal,
  );
}

/** this week's waiver ranks with each configured league's availability */
export async function getWaiverRanks(
  panel: ExpertPanel,
  signal?: AbortSignal,
): Promise<WaiverRanks> {
  return getJson<WaiverRanks>(`/api/waiver-ranks?panel=${panel}`, signal);
}

export async function getTrendingPlayers(
  lookbackHours = 24,
  limit = 25,
  signal?: AbortSignal,
): Promise<TrendingPlayers> {
  const query = new URLSearchParams({
    lookbackHours: String(lookbackHours),
    limit: String(limit),
  });
  return getJson<TrendingPlayers>(`/api/trending/players?${query}`, signal);
}
