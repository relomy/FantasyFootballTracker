import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import type { ByeReason, Checked } from "@/types/dtos";
import { BADGE_BASE, BADGE_TONE } from "./badgeTone";

const LABEL = "no game this week";

/**
 * "BYE" for a roster player whose NFL team is on its bye week this week (GLOSSARY.md "Bye week");
 * a neutral "?" with the reason as tooltip when that could not be determined; nothing otherwise. Attention tone, like the warn injury badges: the player
 * is not available to score, but may play next week. The spelled-out label is the hover title and
 * screen-reader text, never colour alone.
 */
export function ByeBadge({
  byeThisWeek,
}: {
  byeThisWeek?: Checked<boolean, ByeReason> | null;
}) {
  if (!byeThisWeek) return null;
  return <CheckedBye bye={byeThisWeek} />;
}

function CheckedBye({ bye }: { bye: Checked<boolean, ByeReason> }) {
  if (bye.state === "unknown") return <UnknownBye reason={bye.reason} />;
  return bye.value ? <OnBye /> : null;
}

function OnBye() {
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

function UnknownBye({ reason }: { reason: ByeReason }) {
  const label = `Bye week couldn't be checked: ${BYE_REASON_LABEL[reason]}`;
  return (
    <span title={label} className={`${BADGE_BASE} ${BADGE_TONE.neutral}`}>
      <span aria-hidden="true">?</span>
      <span className="sr-only">{label}</span>
    </span>
  );
}
