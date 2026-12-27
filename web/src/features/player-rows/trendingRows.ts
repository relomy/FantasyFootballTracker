// Trending items as rows with each league's standing, and which of them are open to you.
import type { DetailsLeague } from "@/features/player-details/PlayerDetailsCard";
import type { StandingOf } from "@/features/standing/useStandings";
import type { LabelledLeague } from "@/lib/leagueMeta";
import { isAvailable } from "@/lib/ownershipStates";
import type { TrendingPlayer, TrendingSection } from "@/types/dtos";

export function trendingRows(
  section: TrendingSection,
  /** The leagues in view: every configured one, or the chosen one. */
  leagues: LabelledLeague[],
  standingOf: StandingOf<TrendingPlayer>,
) {
  return section.items.map((item) => ({
    player: item.player,
    count: item.activityCount,
    leagues: leagues.map((l) => ({ ...l, ...standingOf(item, l.league) })),
  }));
}

/** Open to you: a free agent or on waivers in at least one league in view. */
export const openToYou = ({ leagues }: { leagues: DetailsLeague[] }) =>
  leagues.some((l) => l.state && isAvailable(l.state.state));

export const unchecked = (l: DetailsLeague): boolean =>
  l.state?.state === "unknown" || l.mineUnchecked;

/** One scale for every list on a screen, so a bar means the same thing all the way down. */
export const largestCount = ({ items }: TrendingSection): number =>
  Math.max(1, ...items.map((i) => i.activityCount));
