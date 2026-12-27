import { BADGE_BASE, BADGE_TONE } from "./badgeTone";

/**
 * Neutral "?" for a value that could not be determined. The spelled-out label, "<noun> couldn't be
 * checked: <reason>", is the hover title and screen-reader text, never colour alone.
 */
export function UnknownBadge({
  noun,
  reasonLabel,
}: {
  noun: string;
  reasonLabel: string;
}) {
  const label = `${noun} couldn't be checked: ${reasonLabel}`;
  return (
    <span title={label} className={`${BADGE_BASE} ${BADGE_TONE.unchecked}`}>
      <span aria-hidden="true">?</span>
      <span className="sr-only">{label}</span>
    </span>
  );
}
