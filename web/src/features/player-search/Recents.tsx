import { Link } from "react-router-dom";
import { Clock } from "lucide-react";
import { NameWithBadges } from "@/components/NameWithBadges";
import { PositionPill } from "@/components/PositionPill";
import type { Recent } from "@/lib/recents";
import { usePlayersFor } from "@/queries/playerSearch";
import { playersUrl } from "./playersUrl";

export function Recents({
  recents,
  onClear,
}: {
  recents: Recent[];
  onClear: () => void;
}) {
  // Injury comes from the current catalog, never the stored copy, so it stays fresh.
  const injuries = usePlayersFor(recents.map((r) => r.playerId)).map(
    (q) => q.data?.injuryStatus,
  );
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
        {recents.map((r, i) => (
          <li
            key={r.playerId}
            className="flex items-center gap-2 border-b border-border py-2 text-sm last:border-0 pointer-coarse:py-3"
          >
            {r.position && <PositionPill position={r.position} />}
            <NameWithBadges injuryStatus={injuries[i]}>
              <Link
                to={playersUrl("", r.playerId)}
                className="flex min-w-0 font-medium hover:underline"
              >
                {/* Truncate inside the link: overflow on the link would clip its touch hit box. */}
                <span className="truncate">{r.fullName}</span>
              </Link>
            </NameWithBadges>
            <span className="text-xs text-muted-foreground">{r.nflTeam}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
