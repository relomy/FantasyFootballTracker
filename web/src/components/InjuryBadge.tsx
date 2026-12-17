import { INJURY_REASON_LABEL } from "@/lib/injuryReasons";
import { injuryOf } from "@/lib/injury";
import type { InjuryInput, InjuryReason } from "@/types/dtos";
import { BADGE_BASE, BADGE_TONE, SEVERITY_TONE } from "./badgeTone";

/**
 * Compact injury code (Q, O, IR…) tinted by severity; nothing for a healthy player. On a roster
 * row whose status could not be read, a neutral "?" with the reason as tooltip.
 * The full status is the hover title and screen-reader text, never colour alone.
 */
export function InjuryBadge({ status }: { status?: InjuryInput }) {
  const checked = checkedInjury(status);
  return checked.state === "unknown" ? (
    <UnknownInjury reason={checked.reason} />
  ) : (
    <KnownInjury code={checked.value} />
  );
}

/** A plain code reads as known; nothing reads as known with no status. */
function checkedInjury(status: InjuryInput) {
  if (typeof status === "object" && status) return status;
  return { state: "known" as const, value: status ?? null };
}

function UnknownInjury({ reason }: { reason: InjuryReason }) {
  const label = `Injury status couldn't be checked: ${INJURY_REASON_LABEL[reason]}`;
  return (
    <span title={label} className={`${BADGE_BASE} ${BADGE_TONE.neutral}`}>
      <span aria-hidden="true">?</span>
      <span className="sr-only">{label}</span>
    </span>
  );
}

function KnownInjury({ code }: { code?: string | null }) {
  const injury = injuryOf(code);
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
