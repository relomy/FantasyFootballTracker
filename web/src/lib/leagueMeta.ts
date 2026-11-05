// League identity: short code plus a stable hue per configured league. Keyed by
// provider + id so the same id on two providers never collides.
import type { ConfiguredLeague } from "@/types/dtos";

export type LeagueMeta = { code: string; hue: number };
export type LeagueMetaMap = Record<string, LeagueMeta>;

// Hues are assigned in configured order, so a league keeps its colour as long as
// the configured list order is unchanged.
const HUES = [152, 38, 262, 200, 330];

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

export function buildLeagueMeta(leagues: ConfiguredLeague[]): LeagueMetaMap {
  const taken = new Set<string>();
  const out: LeagueMetaMap = {};
  leagues.forEach((l, i) => {
    let code = baseCode(l.name);
    while (taken.has(code)) code += "′";
    taken.add(code);
    out[leagueKey(l.provider, l.leagueId)] = {
      code,
      hue: HUES[i % HUES.length],
    };
  });
  return out;
}

/** Inline colour for a league hue; works in light and dark without new tokens. */
export const hueColor = (hue: number, alpha?: number): string =>
  `hsl(${hue} 65% 48%${alpha === undefined ? "" : ` / ${alpha}`})`;
