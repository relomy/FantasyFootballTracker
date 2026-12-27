// League identity: short code per configured league. Keyed by
// provider + id so the same id on two providers never collides.
import type { ConfiguredLeague } from "@/types/dtos";

export type LeagueMeta = { code: string };
export type LeagueMetaMap = Record<string, LeagueMeta>;
export type LabelledLeague = {
  league: ConfiguredLeague;
  key: string;
  meta: LeagueMeta;
};

// Hues are assigned in configured order, so a league keeps its colour as long as
// the configured list order is unchanged.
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

/** Each configured league in order, with its key and its code. */
export function labelLeagues(leagues: ConfiguredLeague[]): LabelledLeague[] {
  const taken = new Set<string>();
  return leagues.map((league) => {
    let code = baseCode(league.name);
    while (taken.has(code)) code += "′";
    taken.add(code);
    return {
      league,
      key: leagueKey(league.provider, league.leagueId),
      meta: { code },
    };
  });
}

/** The leagues a screen is showing: every configured one, or the chosen one and its code. */
export type InView = { leagues: LabelledLeague[]; code: string | undefined };

export function leaguesInView(
  leagues: LabelledLeague[],
  /** The chosen league's key; null with every league in view. */
  selected: string | null,
): InView {
  const chosen = leagues.find((l) => l.key === selected);
  return { leagues: chosen ? [chosen] : leagues, code: chosen?.meta.code };
}

export const nothingIn = (code: string | undefined) => code ?? "your leagues";

export function buildLeagueMeta(leagues: ConfiguredLeague[]): LeagueMetaMap {
  return Object.fromEntries(
    labelLeagues(leagues).map(({ key, meta }) => [key, meta]),
  );
}
