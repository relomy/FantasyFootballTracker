import { LeagueDot } from "@/components/LeagueTag";
import type { LeagueMeta } from "@/lib/leagueMeta";
import type { LeagueState } from "@/lib/ownershipStates";
import { compact } from "@/lib/format";

const TONE: Record<LeagueState["state"], string> = {
  free: "bg-positive/15 text-positive",
  mine: "bg-primary/15 text-primary font-semibold",
  owned: "bg-muted text-foreground",
  unknown: "bg-muted text-muted-foreground",
};

function label(s: LeagueState): string {
  if (s.state === "free") return "Free";
  if (s.state === "mine") return "You";
  if (s.state === "owned") return s.team ?? "Rostered";
  return "…";
}

/** One league's state for a player: coloured league code plus free / team / you. */
export function StateChip({
  meta,
  state,
}: {
  meta: LeagueMeta;
  state: LeagueState;
}) {
  return (
    <span
      className={`inline-flex max-w-full items-center gap-1.5 rounded-md py-0.5 pl-1.5 pr-2 text-[11px] ${TONE[state.state]}`}
    >
      <LeagueDot hue={meta.hue} />
      <b className="font-semibold">{meta.code}</b>
      <span className="truncate">{label(state)}</span>
    </span>
  );
}

export type Delta = { count: number; dir: "add" | "drop" };

/** Trending add/drop count; the 24h window is stated in the tooltip. */
export function DeltaTag({ delta }: { delta?: Delta }) {
  if (!delta) return null;
  const add = delta.dir === "add";
  return (
    <span
      title="Sleeper adds/drops, last 24h"
      className={`font-mono text-xs font-semibold ${add ? "text-positive" : "text-negative"}`}
    >
      {add ? "+" : "−"}
      {compact(delta.count)}
    </span>
  );
}
