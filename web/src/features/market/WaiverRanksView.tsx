import { LoadingState } from "@/features/market/LoadStates";
import { useViewingAsTeams } from "@/features/player-search/useViewingAsTeams";
import { labelLeagues } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type {
  ConfiguredLeague,
  ExpertPanel,
  ReadyWaiverRanks,
} from "@/types/dtos";
import { cellOf, type MyTeams } from "./waiverCell";
import { WaiverGrid, WaiverKey } from "./WaiverGrid";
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
  const { teams, rosters } = useViewingAsTeams(leagues);
  const labelled = labelLeagues(leagues);
  const mine: MyTeams = {
    viewingAs: teams,
    rosters: new Map(labelled.map((l, i) => [l.key, rosters[i]?.data])),
  };
  const chosen = labelled.filter((l) => l.key === selected);
  const inView = chosen.length ? chosen : labelled;
  const unchecked = ranks.positions.some(
    (r) =>
      r.state === "ready" &&
      r.entries.some((e) => cellOf(e, inView, mine).state === "unknown"),
  );
  return (
    <>
      <PartialNotice ranks={ranks} onRetry={onRetry} />
      <WaiverGrid positions={ranks.positions} leagues={inView} mine={mine} />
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
