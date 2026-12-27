import { Link } from "react-router-dom";
import { NameWithBadges } from "@/components/NameWithBadges";
import { PositionPill } from "@/components/PositionPill";
import { sectionLabel } from "@/components/sectionLabel";
import { WaiverTag } from "@/components/WaiverTag";
import { compact, playerLink } from "@/lib/format";
import type { TrendingPlayer } from "@/types/dtos";

/** This league's entry when the player is on waivers here; free agents get no tag. */
function waiversIn(item: TrendingPlayer, leagueId: string) {
  const entry = item.ownership?.availableIn.find(
    (a) => a.leagueId === leagueId,
  );
  return entry?.state === "onWaivers" ? entry : null;
}

/** Trending adds available in this league; waiver targets are tagged "W · {day}". */
export function WorthALook({
  items,
  leagueId,
}: {
  items: TrendingPlayer[];
  leagueId: string;
}) {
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
          Nothing trending is available in this league.
        </p>
      )}
      <ul>
        {items.map((item) => {
          const { player, activityCount } = item;
          const waivers = waiversIn(item, leagueId);
          return (
            <li
              key={player.playerId}
              className="flex items-center gap-2 border-t border-border py-2 text-sm pointer-coarse:py-3"
            >
              <PositionPill position={player.position} />
              <NameWithBadges injuryStatus={player.injuryStatus}>
                <Link
                  to={playerLink(player.playerId)}
                  className="min-w-0 font-medium hover:underline"
                >
                  {player.fullName}
                </Link>
              </NameWithBadges>
              <span className="text-xs text-muted-foreground">
                {player.nflTeam}
              </span>
              {waivers && (
                <WaiverTag
                  clearsAt={waivers.waiverClearsAt}
                  className="rounded bg-wait-cell px-1 py-0.5 text-[11px] font-semibold text-wait-cell-foreground"
                />
              )}
              <span className="w-12 text-right text-xs font-semibold text-being-added">
                +{compact(activityCount)}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
