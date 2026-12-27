import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";
import type { MyTeams } from "./waiverCell";

/** What the cells read "yours" from, and which rosters are still coming or failed. */
export function useMyTeams(
  leagues: ConfiguredLeague[],
  labelled: LabelledLeague[],
): MyTeams {
  const { teams, rosters } = useViewingAsTeams(leagues);
  const keysWhere = (test: (i: number) => boolean) =>
    new Set(labelled.filter((_, i) => test(i)).map((l) => l.key));
  return {
    viewingAs: teams,
    rosters: new Map(labelled.map((l, i) => [l.key, rosters[i]?.data])),
    pending: keysWhere((i) => !!rosters[i]?.isPending),
    failed: keysWhere((i) => !!rosters[i]?.isError && !rosters[i]?.data),
  };
}
