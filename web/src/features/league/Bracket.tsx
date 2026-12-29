import { hasTeam, roundName, statusText, weekText } from "@/lib/playoffs";
import { cn } from "@/lib/utils";
import type { PlayoffBracket, PlayoffGame, PlayoffRound } from "@/types/dtos";
import { PlayoffSpotRow } from "./PlayoffSpotRow";

/** More rounds than this scroll sideways inside their own box. */
const FITS = 3;

const colour = (bright: boolean) =>
  bright ? "z-10 border-yours" : "border-input";

/** The lines from the games that feed this one; yours is brighter. */
function Lines({
  game,
  earlier,
  mineId,
}: {
  game: PlayoffGame;
  earlier: PlayoffGame[];
  mineId: string | null;
}) {
  if (game.from.length === 0) return null;
  const mine = game.from.map(
    (id) =>
      hasTeam(game, mineId) &&
      earlier.some((g) => g.id === id && hasTeam(g, mineId)),
  );
  return (
    <span aria-hidden="true">
      {mine.map((bright, i) => (
        <span
          key={game.from[i]}
          className={cn(
            "absolute -left-4 h-1/4 w-[9px] border-r-2",
            i === 0 ? "top-1/4 border-t-2" : "top-1/2 border-b-2",
            colour(bright),
          )}
        />
      ))}
      <span
        className={cn(
          "absolute top-[calc(50%-1px)] -left-2 w-2 border-t-2",
          colour(mine.includes(true)),
        )}
      />
    </span>
  );
}

function Round({
  bracket,
  round,
  name,
  earlier,
  mineId,
}: {
  bracket: PlayoffBracket;
  round: PlayoffRound;
  name: string;
  earlier: PlayoffGame[];
  mineId: string | null;
}) {
  const when = `${weekText(round.weeks)}${statusText(round.status)}`;
  return (
    <div className="row-span-2 grid grid-rows-subgrid">
      <div className="pb-1 leading-tight">
        <h3 className="text-[0.875rem] font-bold text-heading md:text-base">
          {name}
        </h3>
        <p className="text-[0.75rem] text-muted-foreground md:text-[0.8125rem]">
          {when}
        </p>
      </div>
      <ol
        className="grid auto-rows-fr"
        aria-label={`${name}, ${when.toLowerCase()}`}
      >
        {round.games.map((game) => (
          <li
            key={game.id}
            className="relative flex flex-col justify-center py-[7px]"
          >
            <Lines game={game} earlier={earlier} mineId={mineId} />
            <div className="flex flex-col divide-y divide-border overflow-hidden rounded-lg border border-border bg-card">
              {game.spots.map((spot, i) => (
                <PlayoffSpotRow
                  key={spot.kind === "team" ? spot.teamId : i}
                  game={game}
                  bracket={bracket}
                  spot={spot}
                  mineId={mineId}
                  layout="bracket"
                />
              ))}
            </div>
          </li>
        ))}
      </ol>
    </div>
  );
}

export function Bracket({
  bracket,
  mineId,
}: {
  bracket: PlayoffBracket;
  mineId: string | null;
}) {
  const { rounds } = bracket;
  const long = rounds.length > FITS;
  const column = long ? "minmax(7rem,1fr)" : "minmax(0,1fr)";
  const grid = (
    <div
      className="grid grid-rows-[auto_1fr] gap-x-4"
      style={{ gridTemplateColumns: `repeat(${rounds.length}, ${column})` }}
    >
      {rounds.map((round, i) => (
        <Round
          key={round.weeks[0]}
          bracket={bracket}
          round={round}
          name={roundName(i, rounds.length)}
          earlier={rounds[i - 1]?.games ?? []}
          mineId={mineId}
        />
      ))}
    </div>
  );
  if (!long) return grid;
  return (
    <div
      role="region"
      aria-label="Playoff bracket"
      tabIndex={0}
      className="overflow-x-auto"
    >
      {grid}
    </div>
  );
}
