import { sleeperCounts } from "@/lib/sleeperCounts";
import { useRosterTrending } from "@/queries/rosterTrending";

/** Add and drop counts for rostered players, from the last day and the last week. */
export function useSleeperCounts() {
  const { day, week } = useRosterTrending();
  const counts = sleeperCounts(day.data, week.data);
  return {
    of: counts.of,
    stale: counts.stale,
    failed: counts.failed || !!day.error || !!week.error,
    pending: (!day.data && !day.error) || (!week.data && !week.error),
    /** Known only for a player in one of the drop lists. */
    ageOf: (playerId: string): number | null | undefined =>
      [day, week]
        .flatMap((read) => read.data?.drops.items ?? [])
        .find((t) => t.player.playerId === playerId)?.player.age,
  };
}

export type SleeperCounts = ReturnType<typeof useSleeperCounts>;
