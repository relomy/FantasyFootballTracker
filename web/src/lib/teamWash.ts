// The wash of an NFL team's colour behind a player's photo, fading into the card. Decoration;
// tokens.test.ts holds the text over it to 4.5:1.
import { nflTeamColor } from "@/lib/nflTeamColors";

/** How much team colour is mixed into the card at the left edge. */
export const WASH_STRENGTH = 0.34;
/** Where the wash has faded out, and where the card's text starts, in px from the left. */
export const WASH_END = 190;
export const WASH_TEXT_START = 122;

/** A CSS background; undefined (a plain card) for no team or an unknown one. */
export function teamWash(team: string): string | undefined {
  const color = nflTeamColor(team);
  return color
    ? `linear-gradient(100deg, color-mix(in srgb, ${color} ${WASH_STRENGTH * 100}%, hsl(var(--card))), hsl(var(--card)) ${WASH_END}px)`
    : undefined;
}
