// Persists the last-selected league so `/` can redirect back to it. The URL is
// the source of truth for the current league; this is only the default seed.
import type { ConfiguredLeague } from "@/types/dtos";

const STORAGE_KEY = "fft-last-league";

export type LeagueRef = { provider: string; leagueId: string };

/** Canonical route for a league; the single source of the URL shape. */
export function leaguePath({ provider, leagueId }: LeagueRef): string {
  return `/league/${encodeURIComponent(provider)}/${encodeURIComponent(
    leagueId,
  )}`;
}

const isText = (v: unknown): v is string => typeof v === "string" && v !== "";

export function readLastLeague(): LeagueRef | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (typeof parsed !== "object" || parsed === null) return null;
    const provider = "provider" in parsed ? parsed.provider : undefined;
    const leagueId = "leagueId" in parsed ? parsed.leagueId : undefined;
    if (isText(provider) && isText(leagueId)) return { provider, leagueId };
  } catch {
    // ignore malformed / unavailable storage
  }
  return null;
}

export function writeLastLeague(ref: LeagueRef): void {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(ref));
  } catch {
    // ignore storage failures (private mode, etc.)
  }
}

/** Resolve the default league: last-selected (if still configured), else first. */
export function resolveDefaultLeague(
  leagues: ConfiguredLeague[],
): LeagueRef | null {
  const [first] = leagues;
  if (!first) return null;
  const last = readLastLeague();
  const match =
    last &&
    leagues.find(
      (l) => l.provider === last.provider && l.leagueId === last.leagueId,
    );
  if (match) return { provider: match.provider, leagueId: match.leagueId };
  return { provider: first.provider, leagueId: first.leagueId };
}
