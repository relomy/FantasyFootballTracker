import { apiBase } from "@/lib/env";
import type { League, ProblemDetails } from "@/types/dtos";

type HttpError = {
  status: number;
  problem?: ProblemDetails;
  message: string;
};

function buildUrl(path: string): string {
  const base = apiBase(); // '' or 'https://...'
  return `${base}${path}`; // if base === '' then relative, so Vite proxy handles /api
}

async function parseProblem(
  res: Response
): Promise<ProblemDetails | undefined> {
  const ct = res.headers.get("content-type") || "";
  if (ct.includes("application/json")) {
    try {
      return (await res.json()) as ProblemDetails;
    } catch {
      /* ignore */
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
      message: problem?.title || res.statusText || "Request failed",
    };
    throw err;
  }

  const data = (await res.json()) as T;
  return data;
}

/** Fetch league details */
export async function getLeague(
  provider: string,
  leagueId: string,
  signal?: AbortSignal
): Promise<League> {
  // backend route: /api/leagues/{provider}/{leagueId}
  return getJson<League>(
    `/api/leagues/${encodeURIComponent(provider)}/${encodeURIComponent(
      leagueId
    )}`,
    signal
  );
}

// You can add more later:
// export const getRosters = (provider: string, leagueId: string, signal?: AbortSignal) =>
//   getJson<Roster>(`/api/leagues/${provider}/${leagueId}/roster`, signal);
