import { Link } from "react-router-dom";
import { NameWithBadges } from "@/components/NameWithBadges";
import { PositionPill } from "@/components/PositionPill";
import { SlotLabel } from "@/components/SlotLabel";
import { StatusPill } from "@/components/StatusPill";
import { sectionLabel } from "@/components/sectionLabel";
import { DERIVED_NOTE, type PlayerStatus } from "@/lib/crossReference";
import { groupByPos, playerLink } from "@/lib/format";
import type { RosterPlayer } from "@/types/dtos";

const POS_LABEL: Record<string, string> = {
  QB: "Quarterbacks",
  RB: "Running backs",
  WR: "Wide receivers",
  TE: "Tight ends",
  K: "Kickers",
  DEF: "Defenses",
};

function PlayerRow({ p, status }: { p: RosterPlayer; status: PlayerStatus }) {
  return (
    <li className="flex items-center gap-2 border-t border-border py-2 text-sm first:border-t-0 pointer-coarse:py-3">
      <NameWithBadges injuryStatus={p.injuryStatus} byeThisWeek={p.byeThisWeek}>
        <Link
          to={playerLink(p.playerId)}
          className="min-w-0 font-medium wrap-anywhere hover:underline"
        >
          {p.fullName}
        </Link>
      </NameWithBadges>
      <span
        data-col="team"
        className="w-9 shrink-0 font-mono text-xs text-muted-foreground"
      >
        {p.nflTeam || "FA"}
      </span>
      <span data-col="slot" className="w-14 shrink-0">
        <SlotLabel slot={p.slot} />
      </span>
      <span data-col="status" className="flex w-28 shrink-0 justify-end">
        <StatusPill status={status} />
      </span>
    </li>
  );
}

/** The viewed team's roster grouped by position, with a derived status. */
export function RosterList({
  players,
  statusOf,
}: {
  players: RosterPlayer[];
  statusOf: (playerId: string) => PlayerStatus;
}) {
  return (
    <section
      aria-labelledby="roster-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h2 id="roster-h" className={`mb-1 ${sectionLabel}`}>
        Your roster
      </h2>
      <p className="mb-4 text-[11px] text-muted-foreground">
        Status is derived: {DERIVED_NOTE}
      </p>
      <div className="space-y-5">
        {groupByPos(players).map(([pos, ps]) => (
          <div key={pos}>
            <h3 className="mb-1 flex items-center gap-2">
              <PositionPill position={pos} />
              <span className={sectionLabel}>{POS_LABEL[pos] ?? pos}</span>
              <span className="text-xs text-muted-foreground">{ps.length}</span>
            </h3>
            <ul>
              {ps.map((p) => (
                <PlayerRow
                  key={p.playerId}
                  p={p}
                  status={statusOf(p.playerId)}
                />
              ))}
            </ul>
          </div>
        ))}
      </div>
    </section>
  );
}
