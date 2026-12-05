import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { PositionPill } from "@/components/PositionPill";
import { StatusPill } from "@/components/StatusPill";
import { sectionLabel } from "@/components/sectionLabel";
import { DERIVED_NOTE, type PlayerStatus } from "@/lib/crossReference";
import { groupByPos, playerLink } from "@/lib/format";
import type { Player } from "@/types/dtos";

const POS_LABEL: Record<string, string> = {
  QB: "Quarterbacks",
  RB: "Running backs",
  WR: "Wide receivers",
  TE: "Tight ends",
  K: "Kickers",
  DEF: "Defenses",
};

function PlayerRow({ p, status }: { p: Player; status: PlayerStatus }) {
  return (
    <li className="flex items-center gap-3 border-t border-border py-2 text-sm first:border-t-0">
      <span className="flex min-w-0 flex-1 items-center gap-1.5">
        <Link
          to={playerLink(p.playerId)}
          className="min-w-0 truncate font-medium hover:underline"
        >
          {p.fullName}
        </Link>
        <InjuryBadge status={p.injuryStatus} />
      </span>
      <span className="w-9 font-mono text-xs text-muted-foreground">
        {p.nflTeam || "FA"}
      </span>
      <span className="flex w-28 justify-end">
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
  players: Player[];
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
