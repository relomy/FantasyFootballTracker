// The add and drop counts shown beside a rostered player's name. Adds and drops are kept
// apart, never netted; a player absent from the 24h list falls back to the 7d one.
import type { TrendingPlayers, TrendingSection } from "@/types/dtos";

export type SleeperCount = {
  kind: "add" | "drop";
  count: number;
  week: boolean;
};

const countIn = (section: TrendingSection | undefined, playerId: string) =>
  section?.items.find((t) => t.player.playerId === playerId)?.activityCount;

/** What to say of counts whose refresh failed (ADR 0003); each message once. */
export const staleNotes = (
  sections: (TrendingSection | undefined)[],
): string[] => [
  ...new Set(
    sections.flatMap((s) =>
      s?.isStale ? [s.message ?? "Showing stale data."] : [],
    ),
  ),
];

export function sleeperCounts(
  day: TrendingPlayers | undefined,
  week: TrendingPlayers | undefined,
) {
  const sections = [day?.adds, day?.drops, week?.adds, week?.drops];
  const one = (
    kind: SleeperCount["kind"],
    playerId: string,
  ): SleeperCount[] => {
    const key = kind === "add" ? "adds" : "drops";
    const today = countIn(day?.[key], playerId);
    const count = today ?? countIn(week?.[key], playerId);
    return count === undefined
      ? []
      : [{ kind, count, week: today === undefined }];
  };
  return {
    of: (playerId: string): SleeperCount[] => [
      ...one("add", playerId),
      ...one("drop", playerId),
    ],
    failed: sections.some((s) => s?.isUnavailable),
    stale: staleNotes(sections),
  };
}
