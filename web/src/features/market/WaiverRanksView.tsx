import { LoadingState } from "@/components/LoadStates";
import { PickTeam } from "@/components/PickTeam";
import { useMyTeams } from "@/features/standing/useMyTeams";
import { useVerdictStandings } from "@/features/standing/useStandings";
import { labelLeagues, leaguesInView } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type {
  ConfiguredLeague,
  ExpertPanel,
  ReadyWaiverRanks,
} from "@/types/dtos";
import { ChoosableGrid } from "./ChoosableGrid";
import { cellOf } from "./waiverCell";
import { WaiverKey } from "./WaiverGrid";
import { CapNote, LoadFailed, NoRanks, PartialNotice } from "./WaiverNotices";

type Props = {
  panel: ExpertPanel;
  /** The chosen league's key; null with every league in view. */
  selected: string | null;
  onPanel: (panel: ExpertPanel) => void;
  onRising: () => void;
};

function Ready({
  ranks,
  leagues,
  selected,
  onRetry,
}: {
  ranks: ReadyWaiverRanks;
  leagues: ConfiguredLeague[];
  selected: string | null;
  onRetry: () => void;
}) {
  const standingOf = useVerdictStandings(leagues);
  const inView = leaguesInView(labelLeagues(leagues), selected).leagues;
  const noTeam = useMyTeams(leagues).noTeam.filter(({ key }) =>
    inView.some((l) => l.key === key),
  );
  const unchecked = ranks.positions.some(
    (r) =>
      r.state === "ready" &&
      r.entries.some((e) => cellOf(e, inView, standingOf).state === "unknown"),
  );
  return (
    <>
      <PartialNotice ranks={ranks} onRetry={onRetry} />
      <PickTeam leagues={noTeam} to="to see which of these are yours." />
      <ChoosableGrid ranks={ranks} leagues={inView} standingOf={standingOf} />
      <WaiverKey showUnchecked={unchecked} />
      <CapNote ranks={ranks} />
    </>
  );
}

const Loading = () => <LoadingState label="Loading waiver ranks…" />;

// Only the grid needs the leagues: a panel with no ranks says why without them.
function WithLeagues({
  ranks,
  selected,
  onRetry,
}: {
  ranks: ReadyWaiverRanks;
  selected: string | null;
  onRetry: () => void;
}) {
  const leagues = useLeaguesQuery();
  if (leagues.isError) {
    const again = () => {
      onRetry();
      void leagues.refetch();
    };
    return <LoadFailed panel={ranks.panel} onRetry={again} alert />;
  }
  if (leagues.isPending) return <Loading />;
  return (
    <Ready
      ranks={ranks}
      leagues={leagues.data}
      selected={selected}
      onRetry={onRetry}
    />
  );
}

/** One Expert panel's Waiver rankings for this week as a grid by position. */
export function WaiverRanksView({ panel, selected, ...ways }: Props) {
  const ranks = useWaiverRanks(panel);
  const retry = () => void ranks.refetch();
  if (ranks.isError) return <LoadFailed panel={panel} onRetry={retry} alert />;
  if (ranks.isPending) return <Loading />;
  if (ranks.data.state !== "ready")
    return <NoRanks ranks={ranks.data} onRetry={retry} {...ways} />;
  return <WithLeagues ranks={ranks.data} selected={selected} onRetry={retry} />;
}
