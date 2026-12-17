import type { ReactNode } from "react";
import type { ByeReason, Checked, InjuryInput } from "@/types/dtos";
import { ByeBadge } from "./ByeBadge";
import { InjuryBadge } from "./InjuryBadge";

/**
 * A player's name followed by their injury badge and, on a bye week, a BYE badge. The badges
 * never shrink, so they stay visible in narrow rows; the caller's name element decides whether
 * to wrap or truncate. `inline` suits names in running text.
 */
export function NameWithBadges({
  injuryStatus,
  byeThisWeek,
  inline = false,
  children,
}: {
  injuryStatus?: InjuryInput;
  byeThisWeek?: Checked<boolean, ByeReason> | null;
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
