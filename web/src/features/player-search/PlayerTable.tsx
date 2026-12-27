import { Link } from "react-router-dom";
import { useOwnershipStandings } from "@/features/standing/useStandings";
import { injuryOf } from "@/lib/injury";
import { labelLeagues } from "@/lib/leagueMeta";
import { cn } from "@/lib/utils";
import type { ConfiguredLeague, Player } from "@/types/dtos";
import { LeagueCell } from "./LeagueCell";
import { FROM_LIST } from "./fromList";
import { playersUrl } from "./playersUrl";

export type PlayerRow = {
  playerId: string;
  fullName: string;
  position?: string;
  nflTeam?: string;
  injuryStatus?: string | null;
};

type Props = {
  title: string;
  /** Names the list for screen readers. */
  label: string;
  players: PlayerRow[];
  leagues: ConfiguredLeague[];
  query: string;
  selectedId: string | null;
  onOpen?: (p: Player) => void;
};

// The name, then one 50px column per league.
const columns = (n: number) => ({
  gridTemplateColumns: `minmax(0,1fr)${" 50px".repeat(n)}`,
});
// Past three leagues the names keep this much and the whole table scrolls sideways.
const minWidth = (n: number) => `calc(11rem + ${n * 54 + 16}px)`;

const GRID = "grid items-center gap-x-1 pr-4";
// Stays put while the league columns scroll under it; takes its row's colour so it hides them.
const NAME = "sticky left-0 z-10 self-stretch bg-inherit pl-4";

function Subtitle({ p }: { p: PlayerRow }) {
  const injury = injuryOf(p.injuryStatus);
  return (
    <span className="block text-[13.5px] text-muted-foreground">
      {p.position} {p.nflTeam || "no NFL team"}
      {injury && (
        <>
          ,{" "}
          <span
            className={
              injury.severity === "serious" ? "text-cant-play" : "text-wait"
            }
          >
            {injury.label}
          </span>
        </>
      )}
    </span>
  );
}

/** Players as rows with where each stands, one column per league. */
export function PlayerTable({
  title,
  label,
  players,
  leagues,
  query,
  selectedId,
  onOpen,
}: Props) {
  const standingOf = useOwnershipStandings(
    leagues,
    players.map((p) => p.playerId),
  );
  const labelled = labelLeagues(leagues);
  const style = columns(leagues.length);
  return (
    <section className="-mx-4 overflow-x-auto">
      <div style={{ minWidth: minWidth(leagues.length) }}>
        <div
          className={cn(
            GRID,
            "bg-background pb-[7px] text-[13.5px] font-[650] text-muted-foreground",
          )}
          style={style}
        >
          <h2 className={cn(NAME, "!text-muted-foreground")}>{title}</h2>
          {labelled.map(({ key, meta }) => (
            <span key={key} aria-hidden="true" className="text-center">
              {meta.code}
            </span>
          ))}
        </div>
        <ul aria-label={label}>
          {players.map((p) => (
            <li key={p.playerId} className="border-t border-border">
              <Link
                to={playersUrl(query, p.playerId)}
                state={FROM_LIST}
                onClick={() =>
                  onOpen?.({
                    ...p,
                    position: p.position ?? "",
                    nflTeam: p.nflTeam ?? "",
                  })
                }
                aria-current={p.playerId === selectedId ? "true" : undefined}
                className={cn(
                  GRID,
                  "min-h-[60px] rounded-[10px] bg-background hover:bg-card focus-visible:ring-inset focus-visible:ring-offset-0",
                  p.playerId === selectedId && "lg:bg-card",
                )}
                style={style}
              >
                <span
                  className={cn(
                    NAME,
                    "flex min-w-0 flex-col justify-center rounded-l-[10px] py-[7px]",
                  )}
                >
                  <b className="block text-base font-[620] leading-tight text-heading">
                    {p.fullName}
                  </b>
                  <Subtitle p={p} />
                </span>
                {labelled.map(({ key, league }) => (
                  <LeagueCell
                    key={key}
                    league={league.name}
                    {...standingOf(p.playerId, league)}
                  />
                ))}
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
