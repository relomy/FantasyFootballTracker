import { hasTeam, statusText, weekText } from "@/lib/playoffs";
import { ordinal } from "@/lib/standings";
import { cn } from "@/lib/utils";
import type { PlayoffBracket, PlayoffGame } from "@/types/dtos";
import { PlayoffSpotRow } from "./PlayoffSpotRow";

function Card({
  game,
  bracket,
  mineId,
}: {
  game: PlayoffGame;
  bracket: PlayoffBracket;
  mineId: string | null;
}) {
  const kind =
    game.place === null ? "Placement game" : `${ordinal(game.place)} place`;
  const label = `${kind}, ${weekText(game.weeks).toLowerCase()}`;
  const mine = hasTeam(game, mineId);
  return (
    <div
      role="group"
      aria-label={`${label}${statusText(game.status)}`}
      className={cn(
        "rounded-[10px] border border-border bg-card px-3 py-1.5",
        mine && "bg-yours-cell text-yours-cell-foreground",
      )}
    >
      <p
        className={cn(
          "pt-0.5 text-[0.8125rem]",
          !mine && "text-muted-foreground",
        )}
      >
        {label}
      </p>
      <div className="flex flex-col divide-y divide-border">
        {game.spots.map((spot, i) => (
          <PlayoffSpotRow
            key={spot.kind === "team" ? spot.teamId : i}
            game={game}
            bracket={bracket}
            spot={spot}
            mineId={mineId}
            layout="card"
          />
        ))}
      </div>
    </div>
  );
}

/** The placement games between playoff teams. */
export function PlayoffGames({
  bracket,
  mineId,
}: {
  bracket: PlayoffBracket;
  mineId: string | null;
}) {
  const games = bracket.placementGames;
  if (games.length === 0) return null;
  return (
    <>
      <h3 className="pt-5 pb-2 text-base font-bold text-heading">
        Other playoff games
      </h3>
      <div className="grid gap-2">
        {games.map((game) => (
          <Card key={game.id} game={game} bracket={bracket} mineId={mineId} />
        ))}
      </div>
    </>
  );
}
