import { CouldntCheck } from "@/components/CouldntCheck";
import { Button } from "@/components/ui/button";
import type { Recent } from "@/lib/recents";
import type { ConfiguredLeague, Player } from "@/types/dtos";
import { PlayerTable } from "./PlayerTable";
import { Recents } from "./Recents";

/** The most the suggest endpoint is asked for. */
const LIMIT = 10;

type Props = {
  text: string;
  searching: boolean;
  hits: Player[];
  failed: boolean;
  noResults: boolean;
  onRetry: () => void;
  selectedId: string | null;
  leagues: ConfiguredLeague[];
  recents: Recent[];
  onOpen: (p: Player) => void;
  onClearRecents: () => void;
};

const matches = (n: number) => {
  if (n === LIMIT) return `First ${LIMIT} matches`;
  return n === 1 ? "1 match" : `${n} matches`;
};

type NoHitsProps = Pick<Props, "text" | "failed" | "noResults" | "onRetry">;

// A failed search says so; it is never "no match".
function NoHits({ text, failed, noResults, onRetry }: NoHitsProps) {
  if (failed)
    return (
      <CouldntCheck
        role="alert"
        className="mt-4 px-4 py-3 text-sm text-foreground"
      >
        <p>Couldn't search players.</p>
        <Button variant="outline" size="sm" className="mt-2" onClick={onRetry}>
          Try again
        </Button>
      </CouldntCheck>
    );
  return (
    <p className="pt-4 leading-normal text-muted-foreground">
      {noResults
        ? `No player matches “${text}”. Check the spelling, or try just the last name.`
        : "Searching…"}
    </p>
  );
}

/** What sits under the search box: recents, results, searching, no match or a failed search. */
export function SearchBody(p: Props) {
  if (!p.searching)
    return (
      <Recents
        recents={p.recents}
        leagues={p.leagues}
        selectedId={p.selectedId}
        query={p.text}
        onClear={p.onClearRecents}
      />
    );
  if (p.hits.length === 0) return <NoHits {...p} />;
  return (
    <PlayerTable
      title={matches(p.hits.length)}
      label="Search results"
      players={p.hits}
      leagues={p.leagues}
      query={p.text}
      selectedId={p.selectedId}
      onOpen={p.onOpen}
    />
  );
}
