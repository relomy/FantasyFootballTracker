import type { Recent } from "@/lib/recents";
import { usePlayersFor } from "@/queries/playerSearch";
import type { ConfiguredLeague } from "@/types/dtos";
import { PlayerTable } from "./PlayerTable";

const HINT = "Search any NFL player to see where you can get them.";

type Props = {
  recents: Recent[];
  leagues: ConfiguredLeague[];
  selectedId: string | null;
  query: string;
  onClear: () => void;
};

const Hint = () => (
  <p className="pt-4 leading-normal text-muted-foreground">{HINT}</p>
);

function RecentList({ recents, leagues, selectedId, query, onClear }: Props) {
  // Team and injury come from the current catalog, never only the stored copy, so they stay fresh.
  const current = usePlayersFor(recents.map((r) => r.playerId));
  const players = recents.map((r, i) => ({ ...r, ...current[i]?.data }));
  return (
    <>
      <PlayerTable
        title="Recent"
        label="Recent players"
        players={players}
        leagues={leagues}
        query={query}
        selectedId={selectedId}
      />
      <Hint />
      <button
        onClick={onClear}
        className="mt-3 text-sm text-muted-foreground underline underline-offset-2 hover:text-foreground"
      >
        Clear recent players
      </button>
    </>
  );
}

/** Under an empty search box: recently opened players and the one-line hint. */
export function Recents(props: Props) {
  return props.recents.length > 0 ? <RecentList {...props} /> : <Hint />;
}
