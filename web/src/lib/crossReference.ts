// Pure cross-references between trending and ownership data.
import type { OwnershipSummary, TrendingPlayer } from "@/types/dtos";

const isAvailableSomewhere = (t: TrendingPlayer): boolean =>
  (t.ownership?.availableIn.length ?? 0) > 0;

/**
 * Trending adds available (a free agent or on waivers) in at least one league, or in one given
 * league, in trending order. Leagues with no roster slot for the player never list them.
 */
export function worthALook(
  adds: TrendingPlayer[],
  opts: { leagueId?: string; limit?: number } = {},
): TrendingPlayer[] {
  const available = adds.filter((t) =>
    opts.leagueId
      ? t.ownership?.availableIn.some((a) => a.leagueId === opts.leagueId)
      : isAvailableSomewhere(t),
  );
  return opts.limit === undefined ? available : available.slice(0, opts.limit);
}

/** Trending adds known to be rostered in every league that was checked. */
export const rosteredEverywhere = (adds: TrendingPlayer[]): TrendingPlayer[] =>
  adds.filter(
    (t) => t.ownership?.headline === "owned" && !isAvailableSomewhere(t),
  );

export type AddsSplit = {
  worthALook: TrendingPlayer[];
  onTheMove: TrendingPlayer[];
  rostered: TrendingPlayer[];
};

const rosteredIn = (t: TrendingPlayer, leagueId?: string): boolean =>
  leagueId
    ? (t.ownership?.ownedIn.some((o) => o.leagueId === leagueId) ?? false)
    : rosteredEverywhere([t]).length > 0;

/**
 * Partition trending adds for the Market: available (in one league, or any), rostered
 * (in that league, or in every checked league) and the rest: not known to be available
 * or rostered (missing, unavailable or partial ownership), kept visible as "on the move".
 */
export function splitAdds(
  adds: TrendingPlayer[],
  leagueId?: string,
): AddsSplit {
  const worth = new Set(worthALook(adds, { leagueId }));
  const rest = adds.filter((t) => !worth.has(t));
  return {
    worthALook: adds.filter((t) => worth.has(t)),
    rostered: rest.filter((t) => rosteredIn(t, leagueId)),
    onTheMove: rest.filter((t) => !rosteredIn(t, leagueId)),
  };
}

export function availableInLabel(o: OwnershipSummary | null): string | null {
  if (!o) return null;
  return countedLabel(o);
}

const countedLabel = (o: OwnershipSummary): string =>
  o.checkedLeagues > 0
    ? `Available in ${o.availableIn.length} of ${o.checkedLeagues}`
    : noLeagueCounted(o);

// Each league was Unknown or had No roster slot, so "0 of 0" would say nothing.
const noLeagueCounted = (o: OwnershipSummary): string =>
  o.unavailableLeagues > 0
    ? "Availability unknown"
    : "No roster slot in your leagues";

/** Trending drops that are on the given roster. */
export const droppedOnRoster = (
  drops: TrendingPlayer[],
  rosterIds: Set<string>,
): TrendingPlayer[] => drops.filter((t) => rosterIds.has(t.player.playerId));
