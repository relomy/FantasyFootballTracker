import { droppedOnRoster } from "@/lib/crossReference";
import { cn } from "@/lib/utils";
import type { TeamWithPlayers, TrendingPlayer } from "@/types/dtos";

type Stat = { label: string; sub: string; value: number; tone?: string };

/** Three headline numbers for the viewed team; all derived from loaded data. */
export function StatCards({
  entry,
  drops,
  targets,
}: {
  entry: TeamWithPlayers;
  drops: TrendingPlayer[];
  targets: number;
}) {
  const ids = new Set(entry.players.map((p) => p.playerId));
  const stats: Stat[] = [
    { label: "Players", sub: entry.team.owner, value: entry.players.length },
    {
      label: "Dropped widely",
      sub: "on your roster",
      value: droppedOnRoster(drops, ids).length,
      tone: "text-attention",
    },
    {
      label: "Targets",
      sub: "trending and available",
      value: targets,
      tone: "text-positive",
    },
  ];
  return (
    <section aria-label="Team summary" className="grid grid-cols-3 gap-3">
      {stats.map((s) => (
        <div
          key={s.label}
          className="min-w-0 rounded-xl border border-border bg-card px-3 py-3 md:px-4"
        >
          <div className={cn("text-2xl font-semibold md:text-3xl", s.tone)}>
            {s.value}
          </div>
          <div className="mt-0.5 text-xs font-medium">{s.label}</div>
          <div className="text-xs leading-tight text-muted-foreground">
            {s.sub}
          </div>
        </div>
      ))}
    </section>
  );
}
