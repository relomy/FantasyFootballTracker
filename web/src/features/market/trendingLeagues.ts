// What Rising and Falling share: what they are given, and the notes about a row's leagues.
import type { DetailsLeague } from "@/features/player-details/PlayerDetailsCard";
import { unchecked } from "@/features/player-rows/trendingRows";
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

/** Why nothing else is said: a league that couldn't be checked, or none with a slot. */
export function gapNotes(leagues: DetailsLeague[]): Note[] {
  if (leagues.some(unchecked))
    return [{ text: "Couldn't check", tone: "quiet" }];
  if (!leagues.every((l) => l.state?.state === "noRosterSlot")) return [];
  const [only, ...others] = leagues;
  const where = only && others.length === 0 ? only.meta.code : "your leagues";
  return [{ text: `No slot in ${where}`, tone: "quiet" }];
}
