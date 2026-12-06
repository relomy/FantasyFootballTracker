// GET /api/leagues and GET /api/leagues/{provider}/{leagueId}. Synthetic leagues only.
import type { ConfiguredLeague, League } from "@/types/dtos";

/** The configured leagues, in picker order. */
export const configuredLeagues = [
  {
    provider: "sleeper",
    leagueId: "mock-sl-1",
    name: "Maple Street Dynasty",
    season: 2026,
  },
  {
    provider: "sleeper",
    leagueId: "mock-sl-2",
    name: "Harbor League",
    season: 2026,
  },
  {
    provider: "espn",
    leagueId: "mock-espn-1",
    name: "Office Gridiron",
    season: 2026,
  },
] as const satisfies readonly ConfiguredLeague[];

/** The league `/` opens: the owned-by-me team is preselected there. */
export const [defaultLeague] = configuredLeagues;

export type MockLeagueId = (typeof configuredLeagues)[number]["leagueId"];

/** League details for a configured league; null when it is not configured. */
export function leagueDetail(
  provider: string,
  leagueId: string,
): League | null {
  const league = configuredLeagues.find(
    (l) => l.provider === provider && l.leagueId === leagueId,
  );
  if (!league) return null;
  return {
    leagueId: league.leagueId,
    name: league.name,
    season: league.season,
    platform: league.provider,
    sport: "nfl",
  };
}
