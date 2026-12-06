import { BADGE_BASE, BADGE_TONE } from "./badgeTone";

const LABEL = "no game this week";

/**
 * "BYE" for a roster player whose NFL team is on its bye week this week (GLOSSARY.md "Bye week");
 * nothing otherwise, an unknown bye included. Attention tone, like the warn injury badges: the player
 * is not available to score, but may play next week. The spelled-out label is the hover title and
 * screen-reader text, never colour alone.
 */
export function ByeBadge({ byeThisWeek }: { byeThisWeek?: boolean }) {
  if (!byeThisWeek) return null;
  return (
    <span
      title={`Bye week: ${LABEL}`}
      className={`${BADGE_BASE} ${BADGE_TONE.attention}`}
    >
      <span aria-hidden="true">BYE</span>
      <span className="sr-only">Bye week: {LABEL}</span>
    </span>
  );
}
