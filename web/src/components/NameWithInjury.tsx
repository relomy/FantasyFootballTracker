import type { ReactNode } from "react";
import { ByeBadge } from "./ByeBadge";
import { InjuryBadge } from "./InjuryBadge";

/**
 * A player's name followed by their injury badge, and a BYE badge on a bye week. The badge never shrinks, so it stays
 * visible in narrow rows; the caller's name element decides whether to wrap or truncate.
 * `inline` suits names in running text.
 */
export function NameWithInjury({
  injuryStatus,
  byeThisWeek,
  inline = false,
  children,
}: {
  injuryStatus?: string | null;
  byeThisWeek?: boolean;
  inline?: boolean;
  children: ReactNode;
}) {
  return (
    <span
      className={
        inline
          ? "inline-flex items-center gap-1"
          : "flex min-w-0 flex-1 items-center gap-1.5"
      }
    >
      {children}
      <InjuryBadge status={injuryStatus} />
      <ByeBadge byeThisWeek={byeThisWeek} />
    </span>
  );
}
