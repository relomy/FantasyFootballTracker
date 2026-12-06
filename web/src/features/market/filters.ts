import type { TrendingPlayer } from "@/types/dtos";

export type MarketFilter = { query: string; position: string };

export const NO_POSITION = "all";

/** Case-insensitive name match plus an optional position match. */
export function applyFilter(
  items: TrendingPlayer[],
  { query, position }: MarketFilter,
): TrendingPlayer[] {
  const q = query.trim().toLowerCase();
  return items.filter(
    ({ player }) =>
      player.fullName.toLowerCase().includes(q) &&
      (position === NO_POSITION || player.position === position),
  );
}

export const positionsOf = (items: TrendingPlayer[]): string[] =>
  [...new Set(items.map(({ player }) => player.position))].toSorted();

export function lookbackLabel(hours: number): string {
  return hours === 168 ? "7 days" : `${hours} hours`;
}
