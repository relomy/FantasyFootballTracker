import { Link, useLocation, useNavigate } from "react-router-dom";
import { CouldntCheck } from "@/components/CouldntCheck";
import { Button } from "@/components/ui/button";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import { useGetPlayer } from "@/queries/playerSearch";
import type { ConfiguredLeague } from "@/types/dtos";
import { isFromList } from "./fromList";
import { LeagueList } from "./LeagueList";
import { LeagueMoves } from "./LeagueMoves";
import { PlayerFacts } from "./PlayerFacts";
import { PlayerHeader } from "./PlayerHeader";
import { PlayerWaiverRanks } from "./PlayerWaiverRanks";
import { playersUrl } from "./playersUrl";
import { SleeperWindows } from "./SleeperWindows";

function BackLink({ query }: { query: string }) {
  const navigate = useNavigate();
  const picked = isFromList(useLocation().state);
  return (
    <Link
      to={playersUrl(query)}
      replace
      onClick={(e) => {
        if (!picked) return;
        e.preventDefault();
        void navigate(-1);
      }}
      className="ml-1 mt-1 inline-flex min-h-11 items-center px-3 text-[15px] font-semibold text-heading lg:hidden"
    >
      ‹ Players
    </Link>
  );
}

type Props = {
  playerId: string;
  /** The search text, which the way back keeps. */
  query: string;
  leagues: ConfiguredLeague[];
  leaguesPending: boolean;
  leaguesFailed: boolean;
  meta: LeagueMetaMap;
};

// The whole screen on a phone; the card beside the list on a desktop.
const PAGE =
  "-mx-4 -mt-3.5 overflow-hidden pb-4 md:-mx-10 md:-mt-8 lg:mx-0 lg:mt-0 lg:rounded-[20px] lg:bg-raised";

export function PlayerPage({
  playerId,
  query,
  leagues,
  leaguesPending,
  leaguesFailed,
  meta,
}: Props) {
  const read = useGetPlayer(playerId);
  const player = read.data;
  return (
    <article className={PAGE}>
      <PlayerHeader
        player={player}
        failed={read.isError && !player}
        back={<BackLink query={query} />}
      />
      {read.isPending && (
        <div role="status" className="space-y-3 px-4 pt-4">
          <span className="sr-only">Loading player</span>
          {[1, 2, 3].map((n) => (
            <div
              key={n}
              aria-hidden="true"
              className="h-[62px] animate-pulse rounded-xl bg-muted"
            />
          ))}
        </div>
      )}
      {read.isError && !player && (
        <CouldntCheck
          role="alert"
          className="mx-4 mt-4 px-4 py-3 text-sm text-foreground"
        >
          <p>Couldn't load this player.</p>
          <Button
            variant="outline"
            size="sm"
            className="mt-2"
            onClick={() => void read.refetch()}
          >
            Try again
          </Button>
        </CouldntCheck>
      )}
      {player && (
        <>
          <PlayerFacts player={player} />
          {leaguesFailed ? (
            <CouldntCheck
              role="alert"
              className="mx-4 mt-4 px-4 py-3 text-sm text-foreground"
            >
              Couldn't load your leagues.
            </CouldntCheck>
          ) : (
            <LeagueList
              playerId={playerId}
              position={player.position}
              leagues={leagues}
            />
          )}
          <SleeperWindows playerId={playerId} />
          <PlayerWaiverRanks player={player} />
          <LeagueMoves
            playerId={playerId}
            leagues={leagues}
            leaguesPending={leaguesPending}
            leaguesFailed={leaguesFailed}
            meta={meta}
          />
        </>
      )}
    </article>
  );
}
