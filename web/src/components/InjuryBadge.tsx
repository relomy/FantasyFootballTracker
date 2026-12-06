import { injuryOf } from "@/lib/injury";
import { BADGE_BASE, BADGE_TONE, SEVERITY_TONE } from "./badgeTone";

/**
 * Compact injury code (Q, O, IR…) tinted by severity; nothing for a healthy player.
 * The full status is the hover title and screen-reader text, never colour alone.
 */
export function InjuryBadge({ status }: { status?: string | null }) {
  const injury = injuryOf(status);
  if (!injury) return null;
  return (
    <span
      title={injury.label}
      className={`${BADGE_BASE} ${BADGE_TONE[SEVERITY_TONE[injury.severity]]}`}
    >
      <span aria-hidden="true">{injury.code}</span>
      <span className="sr-only">Injury: {injury.label}</span>
    </span>
  );
}
