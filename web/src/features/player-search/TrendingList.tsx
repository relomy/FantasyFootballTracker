import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { PositionPill } from "@/components/PositionPill";
import type { Player } from "@/types/dtos";
import { DeltaTag, type Delta } from "./StateChip";
import { playersUrl } from "./playersUrl";

export type TrendingRow = {
  player: Player;
  delta: Delta;
  chips: React.ReactNode;
};

/** Titled card of trending players, each linking to its detail view. */
export function TrendingList({
  title,
  hint,
  rows,
  empty,
}: {
  title: string;
  hint: string;
  rows: TrendingRow[];
  empty: string;
}) {
  return (
    <section className="rounded-xl border border-border bg-card p-5">
      <h2 className="mb-1 text-xs font-semibold uppercase tracking-wide text-muted-foreground">
        {title}
      </h2>
      <p className="mb-2 text-xs text-muted-foreground">{hint}</p>
      <ul>
        {rows.map(({ player, delta, chips }) => (
          <li
            key={player.playerId}
            className="border-b border-border last:border-0"
          >
            <Link
              to={playersUrl("", player.playerId)}
              className="-mx-2 block rounded-lg px-2 py-2.5 hover:bg-accent"
            >
              <span className="flex items-center gap-2 text-sm">
                <PositionPill position={player.position} />
                <span className="flex min-w-0 flex-1 items-center gap-1.5">
                  <span className="min-w-0 truncate font-medium">
                    {player.fullName}
                  </span>
                  <InjuryBadge status={player.injuryStatus} />
                </span>
                <span className="text-xs text-muted-foreground">
                  {player.nflTeam}
                </span>
                <DeltaTag delta={delta} />
              </span>
              <span className="mt-1.5 flex flex-wrap items-center gap-1.5">
                {chips}
              </span>
            </Link>
          </li>
        ))}
        {rows.length === 0 && (
          <li className="py-3 text-sm text-muted-foreground">{empty}</li>
        )}
      </ul>
    </section>
  );
}
