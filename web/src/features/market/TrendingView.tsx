// Rising or Falling once the activity and the leagues are read, with any notice about it.
import {
  useTrendingStandings,
  type StandingOf,
} from "@/features/standing/useStandings";
import { useViewingAsTeams } from "@/features/standing/useViewingAsTeams";
import { labelLeagues } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useTrendingPlayers } from "@/queries/trending";
import type {
  ConfiguredLeague,
  TrendingPlayer,
  TrendingPlayers,
} from "@/types/dtos";
import { FallingView } from "./FallingView";
import { ErrorState, LoadingState } from "@/components/LoadStates";
import { RisingView } from "./RisingView";
import { SignalNotices } from "@/components/SignalNotices";
import type { Direction } from "@/features/player-rows/PlayerRows";

type Props = {
  direction: Direction;
  hours: number;
  /** The chosen league's key; null with every league in view. */
  selected: string | null;
};

function Ready({
  data,
  leagues,
  direction,
  selected,
}: Omit<Props, "hours"> & {
  data: TrendingPlayers;
  leagues: ConfiguredLeague[];
}) {
  const standingOf: StandingOf<TrendingPlayer> = useTrendingStandings(leagues);
  const { teams, rosters } = useViewingAsTeams(leagues);
  const labelled = labelLeagues(leagues);
  const chosen = labelled.filter((l) => l.key === selected);
  const inView = chosen.length ? chosen : labelled;
  const section = direction === "add" ? data.adds : data.drops;
  const shared = { section, leagues: inView, standingOf };
  const noTeam = inView.filter((l) => {
    const read = rosters[leagues.indexOf(l.league)];
    return read?.data && !teams.get(l.key);
  });
  return (
    <>
      <SignalNotices section={section} />
      {section.isUnavailable &&
      section.items.length === 0 ? null : direction === "add" ? (
        <RisingView
          {...shared}
          where={chosen[0]?.meta.code ?? "any of your leagues"}
        />
      ) : (
        <FallingView {...shared} noTeam={noTeam} />
      )}
    </>
  );
}

export function TrendingView({ hours, ...view }: Props) {
  const trending = useTrendingPlayers(hours);
  const leagues = useLeaguesQuery();
  if (trending.isError)
    return <ErrorState message="Couldn't load the market. Please try again." />;
  if (leagues.isError)
    return (
      <ErrorState message="Couldn't load your leagues. Please try again." />
    );
  if (trending.isPending || leagues.isPending)
    return <LoadingState label="Loading the market…" />;
  return <Ready data={trending.data} leagues={leagues.data} {...view} />;
}
