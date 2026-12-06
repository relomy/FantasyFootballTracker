import { sectionLabel } from "@/components/sectionLabel";
import { withContentKeys } from "@/lib/contentKeys";
import { groupMovesByTeam } from "@/lib/crossReference";
import type { WaiverEntry } from "@/types/dtos";

const LIMIT = 8;

// Waiver moves carry no id; who came and went, plus the status, identifies one in a group.
const moveKey = (w: WaiverEntry) =>
  `${w.playerAdded?.playerId ?? ""}>${w.playerDropped?.playerId ?? ""}:${w.status}`;

function Move({ w }: { w: WaiverEntry }) {
  return (
    <li className="flex items-start gap-2 border-t border-border py-1.5 text-sm">
      <span className="min-w-0 flex-1">
        {w.playerAdded && (
          <span className="block">
            <span className="mr-1 font-semibold text-positive">+</span>
            {w.playerAdded.fullName}
          </span>
        )}
        {w.playerDropped && (
          <span className="block text-xs text-muted-foreground">
            <span className="mr-1 text-negative">−</span>
            {w.playerDropped.fullName}
          </span>
        )}
      </span>
      {w.status === "pending" && (
        <span className="rounded-full bg-attention/15 px-2 text-[11px] text-attention">
          Pending
        </span>
      )}
      {typeof w.bidAmount === "number" && w.bidAmount > 0 && (
        <span className="font-mono text-xs text-muted-foreground">
          ${w.bidAmount}
        </span>
      )}
    </li>
  );
}

/** Recent waiver moves, de-noised (empty moves dropped) and grouped by team. */
export function LeaguePulse({
  waivers,
  viewingTeamId,
}: {
  waivers: WaiverEntry[];
  viewingTeamId: string | null;
}) {
  const real = waivers.filter((w) => w.playerAdded || w.playerDropped);
  const groups = groupMovesByTeam(real.slice(0, LIMIT));
  return (
    <section
      aria-labelledby="pulse-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h2 id="pulse-h" className={`mb-3 ${sectionLabel}`}>
        League pulse
      </h2>
      {groups.length === 0 && (
        <p className="text-sm text-muted-foreground">No recent moves.</p>
      )}
      <div className="space-y-4">
        {withContentKeys(groups, (g) => g.team).map(({ key, item: g }) => (
          <div key={key}>
            <p className="mb-1 text-xs font-semibold text-muted-foreground">
              {g.team}
              {viewingTeamId !== null && g.teamId === viewingTeamId && (
                <span className="ml-1 text-primary">(you)</span>
              )}
            </p>
            <ul>
              {withContentKeys(g.moves, moveKey).map(({ key: k, item: w }) => (
                <Move key={k} w={w} />
              ))}
            </ul>
          </div>
        ))}
      </div>
    </section>
  );
}
