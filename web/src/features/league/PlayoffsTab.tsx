import { Button } from "@/components/ui/button";
import { champion, yourGameName } from "@/lib/playoffs";
import { cn } from "@/lib/utils";
import type { PlayoffBracket } from "@/types/dtos";
import { usePlayoffsQuery } from "@/queries/playoffs";
import { Bracket } from "./Bracket";
import { PlayoffGames } from "./PlayoffGames";
import { ReadFailed } from "./ReadFailed";

const time = new Intl.DateTimeFormat(undefined, {
  hour: "numeric",
  minute: "2-digit",
});

function Champion({
  bracket,
  mineId,
}: {
  bracket: PlayoffBracket;
  mineId: string | null;
}) {
  const winner = champion(bracket);
  if (!winner) return null;
  return (
    <p
      className={cn(
        "pb-3 font-semibold wrap-break-word",
        winner.teamId === mineId ? "text-yours" : "text-heading",
      )}
    >
      {winner.name} won the championship.
    </p>
  );
}

/** The playoff bracket and placement games, read when the tab opens. */
export function PlayoffsTab({
  provider,
  leagueId,
  mineId,
  onSeeWeek,
}: {
  provider: string;
  leagueId: string;
  mineId: string | null;
  onSeeWeek: () => void;
}) {
  const playoffs = usePlayoffsQuery(provider, leagueId, true);
  const retry = () => void playoffs.refetch();
  const bracket = playoffs.data?.bracket;
  if (!bracket)
    return playoffs.error ? (
      <ReadFailed message="Couldn't load the playoffs." onRetry={retry} />
    ) : (
      <p className="pt-4 text-[0.9375rem] text-muted-foreground">
        Loading playoffs…
      </p>
    );
  const yours = yourGameName(bracket, mineId);
  return (
    <>
      {playoffs.error && (
        <ReadFailed message="Couldn't refresh the scores." onRetry={retry} />
      )}
      <div className="flex items-center justify-between gap-3 py-3">
        <p className="text-[0.8125rem] text-muted-foreground">
          Scores from {time.format(playoffs.dataUpdatedAt)}
        </p>
        <Button
          variant="secondary"
          className="h-9 rounded-full px-4 text-[0.875rem] font-semibold"
          disabled={playoffs.isFetching}
          onClick={retry}
        >
          {playoffs.isFetching ? "Refreshing…" : "Refresh"}
        </Button>
      </div>
      <Champion bracket={bracket} mineId={mineId} />
      <Bracket bracket={bracket} mineId={mineId} />
      {yours && (
        <Button
          variant="ghost"
          className="mt-3 flex h-auto min-h-11 w-full justify-between rounded-[10px] bg-yours-cell px-3 text-left text-[0.9375rem] font-semibold whitespace-normal text-yours-cell-foreground"
          onClick={onSeeWeek}
        >
          See both lineups in your {yours}
          <span aria-hidden="true">›</span>
        </Button>
      )}
      <PlayoffGames bracket={bracket} mineId={mineId} />
    </>
  );
}
