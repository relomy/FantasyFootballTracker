import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { LeagueTag } from "@/components/LeagueTag";
import { PositionPill } from "@/components/PositionPill";
import { compact, playerLink } from "@/lib/format";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import type { AvailableLeagueRef, TrendingPlayer } from "@/types/dtos";

export type MarketKind = "add" | "drop";

const waiversOf = (l: AvailableLeagueRef) =>
  l.state === "onWaivers" ? { clearsAt: l.waiverClearsAt } : undefined;

/** Leagues where the player can be got; waiver leagues are tagged "W · {day}". */
function AvailableIn({
  item,
  meta,
}: {
  item: TrendingPlayer;
  meta: LeagueMetaMap;
}) {
  const available = item.ownership?.availableIn ?? [];
  if (available.length === 0) return null;
  return (
    <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
      <span className="text-[11px] text-muted-foreground">Available in</span>
      {available.map((l) => {
        const m = meta[leagueKey(l.provider, l.leagueId)];
        return m ? (
          <LeagueTag
            key={`${l.provider}:${l.leagueId}`}
            code={m.code}
            hue={m.hue}
            name={l.leagueName}
            waivers={waiversOf(l)}
          />
        ) : null;
      })}
    </div>
  );
}

/** One trending player: rank, name, position, NFL team, Available in tags and the delta. */
export function MarketRow({
  item,
  rank,
  kind,
  meta,
  dim = false,
}: {
  item: TrendingPlayer;
  rank: number;
  kind: MarketKind;
  meta: LeagueMetaMap;
  dim?: boolean;
}) {
  const { player } = item;
  const isAdd = kind === "add";
  return (
    <li
      className={`flex items-start gap-3 px-4 py-3 ${dim ? "opacity-60" : ""}`}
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
        {isAdd && <AvailableIn item={item} meta={meta} />}
      </div>
      <div
        className={`pt-0.5 text-right text-sm font-semibold tabular-nums ${isAdd ? "text-positive" : "text-negative"}`}
      >
        {isAdd ? "+" : "−"}
        {compact(item.activityCount)}
      </div>
    </li>
  );
}
