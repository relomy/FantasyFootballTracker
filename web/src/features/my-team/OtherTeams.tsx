import { useState } from "react";
import { Link } from "react-router-dom";
import { ChevronDown } from "lucide-react";
import { NameWithBadges } from "@/components/NameWithBadges";
import { PositionPill } from "@/components/PositionPill";
import { sectionLabel } from "@/components/sectionLabel";
import { cn } from "@/lib/utils";
import { formatStandings, groupByPos, playerLink } from "@/lib/format";
import type { TeamWithPlayers } from "@/types/dtos";

function TeamPlayers({ players }: { players: TeamWithPlayers["players"] }) {
  return (
    <div className="space-y-1.5 bg-muted/40 px-4 py-3 text-sm">
      {groupByPos(players).map(([pos, ps]) => (
        <div key={pos} className="flex gap-3">
          <div className="w-10 shrink-0 pt-0.5">
            <PositionPill position={pos} />
          </div>
          <p className="leading-6">
            {ps.map((p, i) => (
              <span key={p.playerId}>
                <NameWithBadges injuryStatus={p.injuryStatus} inline>
                  <Link to={playerLink(p.playerId)} className="hover:underline">
                    {p.fullName}
                  </Link>
                </NameWithBadges>
                {i < ps.length - 1 && ", "}
              </span>
            ))}
          </p>
        </div>
      ))}
    </div>
  );
}

function Standings({ team }: { team: TeamWithPlayers["team"] }) {
  const text = formatStandings(team);
  return text ? <span className="block">{text}</span> : null;
}

function TeamRow({
  entry,
  open,
  toggle,
  onView,
}: {
  entry: TeamWithPlayers;
  open: boolean;
  toggle: () => void;
  onView: () => void;
}) {
  const { team, players } = entry;
  return (
    <li className="border-t border-border first:border-t-0">
      <button
        type="button"
        onClick={toggle}
        aria-expanded={open}
        className="flex w-full items-center gap-3 px-4 py-3 text-left hover:bg-muted/40"
      >
        <ChevronDown
          aria-hidden="true"
          className={cn(
            "size-4 shrink-0 text-muted-foreground transition-transform",
            !open && "-rotate-90",
          )}
        />
        <span className="min-w-0 flex-1">
          <span className="block truncate text-sm font-medium">
            {team.name}
          </span>
          <span className="block truncate text-xs text-muted-foreground">
            {team.owner}
          </span>
        </span>
        <span className="shrink-0 text-right text-xs text-muted-foreground">
          <Standings team={team} />
          <span className="block">{players.length} players</span>
        </span>
      </button>
      {open && (
        <>
          <TeamPlayers players={players} />
          <button
            type="button"
            onClick={onView}
            className="px-4 pb-3 pt-1 text-xs font-medium text-primary hover:underline pointer-coarse:py-3.5"
          >
            View as this team
          </button>
        </>
      )}
    </li>
  );
}

/** Collapsible rows for every team except the one being viewed. */
export function OtherTeams({
  teams,
  title,
  onView,
}: {
  teams: TeamWithPlayers[];
  title: string;
  onView: (teamId: string) => void;
}) {
  const [openIds, setOpenIds] = useState<Set<string>>(new Set());
  const toggle = (id: string) =>
    setOpenIds((s) => {
      const next = new Set(s);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  return (
    <section aria-label={title}>
      <h2 className={`mb-3 ${sectionLabel}`}>
        {title} · {teams.length}
      </h2>
      <ul className="overflow-hidden rounded-xl border border-border bg-card">
        {teams.map((t) => (
          <TeamRow
            key={t.team.teamId}
            entry={t}
            open={openIds.has(t.team.teamId)}
            toggle={() => toggle(t.team.teamId)}
            onView={() => onView(t.team.teamId)}
          />
        ))}
      </ul>
    </section>
  );
}
