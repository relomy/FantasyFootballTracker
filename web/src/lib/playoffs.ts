import { ordinal } from "@/lib/format";
import type {
  PlayoffBracket,
  PlayoffGame,
  PlayoffSpot,
  PlayoffStatus,
} from "@/types/dtos";

/** A round's column heading; the last two have their own names. */
export function roundName(index: number, rounds: number): string {
  if (index === rounds - 1) return "Final";
  return index === rounds - 2 ? "Semifinals" : `Round ${index + 1}`;
}

export function weekText(weeks: number[]): string {
  return weeks.length > 1
    ? `Weeks ${weeks[0]}–${weeks.at(-1)}`
    : `Week ${weeks[0]}`;
}

/** ", live" or ", final"; a game or round still to come says nothing. */
export function statusText(status: PlayoffStatus): string {
  return status === "upcoming" ? "" : `, ${status}`;
}

export function hasTeam(game: PlayoffGame, teamId: string | null): boolean {
  return game.spots.some((s) => s.kind === "team" && s.teamId === teamId);
}

/** What to call your game of this week, or null when you have none against an opponent. */
export function yourGameName(
  { rounds, placementGames }: PlayoffBracket,
  mineId: string | null,
): string | null {
  const yours = (game: PlayoffGame) =>
    game.thisWeek && game.spots.length > 1 && hasTeam(game, mineId);
  const index = rounds.findIndex((r) => r.games.some(yours));
  if (index >= 0) {
    if (index === rounds.length - 1) return "final";
    return index === rounds.length - 2 ? "semifinal" : "playoff game";
  }
  const placement = placementGames.find(yours);
  if (!placement) return null;
  return placement.place === null
    ? "placement game"
    : `${ordinal(placement.place)} place game`;
}

/** A team's line sits in the bracket or in a placement card, which spells out "seed". */
export type Layout = "bracket" | "card";

/**
 * What a spot nobody holds yet reads: the seeds of the bracket game it waits on, or
 * "To be decided" until that game has both its teams.
 */
export function undecidedText(
  spot: Exclude<PlayoffSpot, { kind: "team" }>,
  { rounds }: PlayoffBracket,
  layout: Layout,
): string {
  const gameId = spot.kind === "awaited" ? spot.gameId : null;
  const feeder = rounds.flatMap((r) => r.games).find((g) => g.id === gameId);
  const seeds = (feeder?.spots ?? [])
    .flatMap((s) => (s.kind === "team" ? [s.seed] : []))
    .filter((seed) => seed !== null)
    .toSorted((a, b) => a - b);
  if (spot.kind === "open" || seeds.length < 2) return "To be decided";
  const word = spot.outcome === "winner" ? "Winner" : "Loser";
  const unit = layout === "card" ? " seed" : "";
  // The pairing wraps as one piece: non-breaking spaces inside it.
  const pairing = seeds.map((s) => `${s}${unit}`).join(" vs ");
  return `${word} of ${pairing.replaceAll(" ", "\u00a0")}`;
}

/** The winner of the final, once the provider names one. */
export function champion({ rounds }: PlayoffBracket) {
  const final = rounds.at(-1)?.games[0];
  return final?.spots
    .flatMap((s) => (s.kind === "team" ? [s] : []))
    .find((s) => s.teamId === final.winnerTeamId);
}
