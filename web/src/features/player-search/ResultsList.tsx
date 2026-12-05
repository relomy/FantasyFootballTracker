import { Link } from "react-router-dom";
import { InjuryBadge } from "@/components/InjuryBadge";
import { PositionPill } from "@/components/PositionPill";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { leagueStates } from "@/lib/ownershipStates";
import { useOwnershipFor } from "@/queries/playerSearch";
import type { ConfiguredLeague, Player } from "@/types/dtos";
import { DeltaTag, StateChip, type Delta } from "./StateChip";
import { playersUrl } from "./playersUrl";
import { useViewingAsTeams } from "./useViewingAsTeams";

type Props = {
  hits: Player[];
  query: string;
  selectedId: string | null;
  leagues: ConfiguredLeague[];
  meta: LeagueMetaMap;
  deltas: Map<string, Delta>;
  onOpen: (p: Player) => void;
};

export function ResultsList({
  hits,
  query,
  selectedId,
  leagues,
  meta,
  deltas,
  onOpen,
}: Props) {
  const owns = useOwnershipFor(hits.map((h) => h.playerId));
  const { teams } = useViewingAsTeams(leagues);
  return (
    <ul
      className="overflow-hidden rounded-xl border border-border bg-card"
      aria-label="Search results"
    >
      {hits.map((h, i) => (
        <li
          key={h.playerId}
          className={`border-b border-border last:border-0 ${h.playerId === selectedId ? "bg-accent" : ""}`}
        >
          <Link
            to={playersUrl(query, h.playerId)}
            onClick={() => onOpen(h)}
            className="block px-4 py-3 hover:bg-accent"
          >
            <span className="flex items-center gap-2">
              <PositionPill position={h.position} />
              <span className="flex min-w-0 flex-1 items-center gap-1.5">
                <span className="min-w-0 truncate text-sm font-medium">
                  {h.fullName}
                </span>
                <InjuryBadge status={h.injuryStatus} />
              </span>
              <span className="text-xs text-muted-foreground">{h.nflTeam}</span>
              <DeltaTag delta={deltas.get(h.playerId)} />
            </span>
            <span className="mt-1.5 flex flex-wrap gap-1.5">
              {leagueStates(leagues, owns[i]?.data, teams).map((s) => {
                const m = meta[leagueKey(s.provider, s.leagueId)];
                return m ? (
                  <StateChip
                    key={`${s.provider}${s.leagueId}`}
                    meta={m}
                    state={s}
                  />
                ) : null;
              })}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
