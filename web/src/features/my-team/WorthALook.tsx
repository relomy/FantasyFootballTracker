import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { PositionPill } from "@/components/PositionPill";
import { sectionLabel } from "@/components/sectionLabel";
import { compact, playerLink } from "@/lib/format";
import type { TrendingPlayer } from "@/types/dtos";

/** Trending adds that are free in this league. */
export function WorthALook({ items }: { items: TrendingPlayer[] }) {
  return (
    <section
      aria-labelledby="worth-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h2 id="worth-h" className={`mb-3 ${sectionLabel}`}>
        Worth a look
      </h2>
      {items.length === 0 && (
        <p className="text-sm text-muted-foreground">
          Nothing trending is free in this league.
        </p>
      )}
      <ul>
        {items.map(({ player, activityCount }) => (
          <li
            key={player.playerId}
            className="flex items-center gap-2 border-t border-border py-2 text-sm"
          >
            <PositionPill position={player.position} />
            <span className="flex min-w-0 flex-1 items-center gap-1.5">
              <Link
                to={playerLink(player.playerId)}
                className="min-w-0 truncate font-medium hover:underline"
              >
                {player.fullName}
              </Link>
              <InjuryBadge status={player.injuryStatus} />
            </span>
            <span className="text-xs text-muted-foreground">
              {player.nflTeam}
            </span>
            <span className="w-12 text-right font-mono text-xs font-semibold text-positive">
              +{compact(activityCount)}
            </span>
          </li>
        ))}
      </ul>
    </section>
  );
}
