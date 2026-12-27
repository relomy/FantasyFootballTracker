// The picture of a player on Sleeper's public image host: a headshot, or a defense's team logo.
import { canonicalNflTeam } from "@/lib/nflTeamColors";

export type Pictured = {
  /** Absent for an Unmatched player, who has no headshot. */
  playerId?: string;
  position: string;
  nflTeam: string;
};

const HOST = "https://sleepercdn.com";

export const isDefense = (position: string): boolean =>
  position === "DEF" || position === "DST";

export function playerImage({
  playerId,
  position,
  nflTeam,
}: Pictured): string | null {
  if (isDefense(position)) {
    const team = canonicalNflTeam(nflTeam).toLowerCase();
    return team
      ? `${HOST}/images/team_logos/nfl/${encodeURIComponent(team)}.png`
      : null;
  }
  return playerId
    ? `${HOST}/content/nfl/players/thumb/${encodeURIComponent(playerId)}.jpg`
    : null;
}
