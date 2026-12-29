/** What a Defense rank says about the matchup: nothing for the middle of the 32. */
export function matchupEase(rank: number): "Easy" | "Tough" | null {
  if (rank >= 25) return "Easy";
  return rank <= 8 ? "Tough" : null;
}
