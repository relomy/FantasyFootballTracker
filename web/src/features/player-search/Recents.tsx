import { Link } from "react-router-dom";
import { Clock } from "lucide-react";
import { PositionPill } from "@/components/PositionPill";
import type { Recent } from "@/lib/recents";
import { playersUrl } from "./playersUrl";

export function Recents({
  recents,
  onClear,
}: {
  recents: Recent[];
  onClear: () => void;
}) {
  if (recents.length === 0) return null;
  return (
    <section className="rounded-xl border border-border bg-card p-5">
      <div className="mb-2 flex items-center justify-between">
        <h2 className="flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-muted-foreground">
          <Clock size={12} /> Recent
        </h2>
        <button
          className="text-xs text-muted-foreground hover:underline"
          onClick={onClear}
        >
          Clear
        </button>
      </div>
      <ul>
        {recents.map((r) => (
          <li
            key={r.playerId}
            className="flex items-center gap-2 border-b border-border py-2 text-sm last:border-0"
          >
            {r.position && <PositionPill position={r.position} />}
            <Link
              to={playersUrl("", r.playerId)}
              className="min-w-0 flex-1 truncate font-medium hover:underline"
            >
              {r.fullName}
            </Link>
            <span className="text-xs text-muted-foreground">{r.nflTeam}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
