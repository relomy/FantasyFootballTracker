import type { ReactNode } from "react";
import { InjuryBadge } from "./InjuryBadge";

/**
 * A player's name followed by their injury badge. The name truncates and the badge never
 * shrinks, so it stays visible in narrow rows. `inline` suits names in running text.
 */
export function NameWithInjury({
  injuryStatus,
  inline = false,
  children,
}: {
  injuryStatus?: string | null;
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
    </span>
  );
}
