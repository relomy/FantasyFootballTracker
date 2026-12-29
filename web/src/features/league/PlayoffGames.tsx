import { hasTeam, ordinal, statusText, weekText } from "@/lib/playoffs";
import { cn } from "@/lib/utils";
import type { PlayoffGame } from "@/types/dtos";
import { PlayoffSpotRow } from "./PlayoffSpotRow";

function Card({ game, mineId }: { game: PlayoffGame; mineId: string | null }) {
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
  games,
  mineId,
}: {
  games: PlayoffGame[];
  mineId: string | null;
}) {
  if (games.length === 0) return null;
  return (
    <>
      <h3 className="pt-5 pb-2 text-base font-bold text-heading">
        Other playoff games
      </h3>
      <div className="grid gap-2">
        {games.map((game) => (
          <Card key={game.id} game={game} mineId={mineId} />
        ))}
      </div>
    </>
  );
}
