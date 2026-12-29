import type { PlayoffBracket, PlayoffGame, PlayoffStatus } from "@/types/dtos";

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

export function ordinal(place: number): string {
  const suffix = { 1: "st", 2: "nd", 3: "rd" }[place % 10];
  const teen = place % 100 >= 11 && place % 100 <= 13;
  return `${place}${teen || !suffix ? "th" : suffix}`;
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
