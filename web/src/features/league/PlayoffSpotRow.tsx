import { cn } from "@/lib/utils";
import type { PlayoffGame, PlayoffSpot } from "@/types/dtos";

/** A team's line in the bracket box or placement card. */
type Layout = "bracket" | "card";

function undecided(
  spot: Exclude<PlayoffSpot, { kind: "team" }>,
  layout: Layout,
): string {
  if (spot.kind === "open") return "To be decided";
  const word = spot.outcome === "winner" ? "Winner" : "Loser";
  const seeds = spot.seeds.map((s) =>
    layout === "card" ? `${s} seed` : `${s}`,
  );
  return `${word} of ${seeds.join(" vs ")}`;
}

function Score({
  game,
  spot,
  layout,
}: {
  game: PlayoffGame;
  spot: Extract<PlayoffSpot, { kind: "team" }>;
  layout: Layout;
}) {
  const won = game.winnerTeamId === spot.teamId;
  const lost = game.winnerTeamId !== null && !won;
  const bye = game.spots.length === 1;
  const bracket = bye
    ? "col-start-2 text-[0.75rem]"
    : "col-start-2 text-base [font-stretch:75%] md:text-lg";
  return (
    <span
      className={cn(
        "row-start-1 justify-self-end whitespace-nowrap tabular-nums",
        layout === "card" ? "type-number col-start-3" : bracket,
        lost ? "font-normal" : "font-semibold",
      )}
    >
      {bye ? "Bye" : spot.score?.toFixed(2)}
      {won && <span className="sr-only">, winner</span>}
    </span>
  );
}

type Team = Extract<PlayoffSpot, { kind: "team" }>;

/** A bracket row and a placement card set the same three parts out differently. */
const LAYOUT = {
  bracket: {
    row: "grid-cols-[auto_minmax(0,1fr)] gap-x-1.5 px-1.5 md:px-2.5",
    name: "type-cell col-span-2 row-start-2 md:text-base",
    // Your row is filled; a card holding your game is filled as a whole.
    mine: "bg-yours-cell text-yours-cell-foreground",
    seedMark: " You",
    nameMark: "",
  },
  card: {
    row: "grid-cols-[auto_minmax(0,1fr)_auto] gap-x-2.5",
    name: "type-name col-start-2",
    mine: "",
    seedMark: "",
    nameMark: "You",
  },
} as const;

function TeamRow({
  game,
  spot,
  mine,
  layout,
}: {
  game: PlayoffGame;
  spot: Team;
  mine: boolean;
  layout: Layout;
}) {
  const style = LAYOUT[layout];
  const lost = game.winnerTeamId !== null && game.winnerTeamId !== spot.teamId;
  const weight = lost ? "font-normal" : "font-semibold";
  const quiet = lost ? "text-muted-foreground" : "";
  return (
    <p
      className={cn(
        "grid min-h-[38px] flex-1 content-center items-baseline py-1",
        style.row,
        mine ? style.mine : quiet,
      )}
    >
      <span className="col-start-1 row-start-1 text-[0.75rem] font-semibold whitespace-nowrap md:text-[0.8125rem]">
        <span className="sr-only">Seed </span>
        {spot.seed}
        {mine && style.seedMark}
      </span>
      <span
        className={cn(
          "min-w-0 leading-tight wrap-break-word",
          style.name,
          weight,
        )}
      >
        {spot.name}
        <span className="ml-1.5 text-[0.75rem] empty:hidden">
          {mine && style.nameMark}
        </span>
      </span>
      <Score game={game} spot={spot} layout={layout} />
    </p>
  );
}

export function PlayoffSpotRow({
  game,
  spot,
  mineId,
  layout,
}: {
  game: PlayoffGame;
  spot: PlayoffSpot;
  mineId: string | null;
  layout: Layout;
}) {
  if (spot.kind !== "team")
    return (
      <p
        className={cn(
          "flex min-h-[38px] flex-1 items-center py-1 text-[0.8125rem] leading-tight text-muted-foreground md:text-[0.9375rem]",
          layout === "card" ? "text-[0.9375rem]" : "px-1.5 md:px-2.5",
        )}
      >
        {undecided(spot, layout)}
      </p>
    );
  return (
    <TeamRow
      game={game}
      spot={spot}
      mine={spot.teamId === mineId}
      layout={layout}
    />
  );
}
