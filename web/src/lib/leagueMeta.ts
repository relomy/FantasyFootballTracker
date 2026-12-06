// League identity: short code plus a stable hue per configured league. Keyed by
// provider + id so the same id on two providers never collides.
import type { ConfiguredLeague } from "@/types/dtos";

export type LeagueMeta = { code: string; hue: number };
export type LeagueMetaMap = Record<string, LeagueMeta>;
export type LabelledLeague = {
  league: ConfiguredLeague;
  key: string;
  meta: LeagueMeta;
};

// Hues are assigned in configured order, so a league keeps its colour as long as
// the configured list order is unchanged.
const HUES: readonly [number, ...number[]] = [152, 38, 262, 200, 330];

/** Repeats a non-empty list forever; non-empty, so `next()` always yields. */
function* cycle<T>(items: readonly [T, ...T[]]): Generator<T, never> {
  for (;;) yield* items;
}

export const leagueKey = (provider: string, leagueId: string): string =>
  `${provider}:${leagueId}`;

function baseCode(name: string): string {
  const words = name
    .replace(/^the\s+/i, "")
    .split(/\s+/)
    .filter(Boolean);
  const raw =
    words.length > 1 ? words.map((w) => w[0]).join("") : (words[0] ?? "?");
  return raw.toUpperCase().slice(0, words.length > 1 ? 3 : 2);
}

/** Each configured league in order, with its key and its code and hue. */
export function labelLeagues(leagues: ConfiguredLeague[]): LabelledLeague[] {
  const taken = new Set<string>();
  const hues = cycle(HUES);
  return leagues.map((league) => {
    let code = baseCode(league.name);
    while (taken.has(code)) code += "′";
    taken.add(code);
    return {
      league,
      key: leagueKey(league.provider, league.leagueId),
      meta: { code, hue: hues.next().value },
    };
  });
}

export function buildLeagueMeta(leagues: ConfiguredLeague[]): LeagueMetaMap {
  return Object.fromEntries(
    labelLeagues(leagues).map(({ key, meta }) => [key, meta]),
  );
}

/** Inline colour for a league hue; works in light and dark without new tokens. */
export const hueColor = (hue: number, alpha?: number): string =>
  `hsl(${hue} 65% 48%${alpha === undefined ? "" : ` / ${alpha}`})`;
