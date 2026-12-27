import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { PositionPill } from "@/components/PositionPill";
import { compact, playerLink } from "@/lib/format";
import { LeagueRefsLine } from "./LeagueRefsLine";
import type { MarketLens } from "./marketLens";
import { ownedRefIsMine } from "@/lib/ownershipStates";
import type { AvailableLeagueRef, TrendingPlayer } from "@/types/dtos";

export type MarketKind = "add" | "drop";

const waiversOf = (l: AvailableLeagueRef) =>
  l.state === "onWaivers" ? { clearsAt: l.waiverClearsAt } : undefined;

/** Where the player can be got (adds only) and where they are rostered. */
function LeagueLines({
  item,
  lens,
  showAvailable,
}: {
  item: TrendingPlayer;
  lens: MarketLens;
  showAvailable: boolean;
}) {
  return (
    <>
      {showAvailable && (
        <LeagueRefsLine
          label="Available in"
          refs={item.ownership?.availableIn ?? []}
          meta={lens.meta}
          tagProps={(l) => ({ waivers: waiversOf(l) })}
        />
      )}
      <LeagueRefsLine
        label="Rostered in"
        refs={item.ownership?.ownedIn ?? []}
        meta={lens.meta}
        tagProps={(l) => ({ mine: ownedRefIsMine(l, lens.viewingAs) })}
      />
    </>
  );
}

/** One trending player: rank, name, position, NFL team, league tags and the delta. */
export function MarketRow({
  item,
  rank,
  kind,
  lens,
  dim = false,
}: {
  item: TrendingPlayer;
  rank: number;
  kind: MarketKind;
  lens: MarketLens;
  dim?: boolean;
}) {
  const { player } = item;
  const isAdd = kind === "add";
  return (
    <li
      className={`flex items-start gap-3 px-4 py-3 ${dim ? "text-muted-foreground" : ""}`}
    >
      <span className="w-5 pt-0.5 text-right text-xs tabular-nums text-muted-foreground">
        {rank}
      </span>
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
          <Link
            to={playerLink(player.playerId)}
            className="text-sm font-medium hover:underline"
          >
            {player.fullName}
          </Link>
          <InjuryBadge status={player.injuryStatus} />
          <PositionPill position={player.position} />
          <span className="text-xs text-muted-foreground">
            {player.nflTeam}
          </span>
        </div>
        <LeagueLines item={item} lens={lens} showAvailable={isAdd} />
      </div>
      <div
        className={`pt-0.5 text-right text-sm font-semibold tabular-nums ${isAdd ? "text-being-added" : "text-being-dropped"}`}
      >
        {isAdd ? "+" : "−"}
        {compact(item.activityCount)}
      </div>
    </li>
  );
}
