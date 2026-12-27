// What Rising and Falling share: each item's leagues in view, and the notes about them.
import type { DetailsLeague } from "@/features/player-details/PlayerDetailsCard";
import type { StandingOf } from "@/features/standing/useStandings";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { TrendingPlayer, TrendingSection } from "@/types/dtos";
import type { Note } from "./CompactRows";

export type TrendingViewProps = {
  section: TrendingSection;
  /** The leagues in view: every configured one, or the chosen one. */
  leagues: LabelledLeague[];
  standingOf: StandingOf<TrendingPlayer>;
};

export function rowsOf({ section, leagues, standingOf }: TrendingViewProps) {
  return section.items.map((item) => ({
    player: item.player,
    count: item.activityCount,
    leagues: leagues.map((l) => ({ ...l, ...standingOf(item, l.league) })),
  }));
}

/** One scale for every list on a tab, so a bar means the same thing all the way down. */
export const largestCount = ({ items }: TrendingSection): number =>
  Math.max(1, ...items.map((i) => i.activityCount));

export const unchecked = (l: DetailsLeague): boolean =>
  l.state?.state === "unknown" || l.mineUnchecked;

/** Why nothing else is said: a league that couldn't be checked, or none with a slot. */
export function gapNotes(leagues: DetailsLeague[]): Note[] {
  if (leagues.some(unchecked))
    return [{ text: "Couldn't check", tone: "quiet" }];
  return leagues.every((l) => l.state?.state === "noRosterSlot")
    ? [{ text: "No slot in your leagues", tone: "quiet" }]
    : [];
}
