// Players as rows, with or without a bar scaled to a count; choosing one opens its details
// under it.
// Knows nothing about the screen it is on: the caller supplies each league's standing.
import { useId } from "react";
import { ExpertRanksLine } from "@/features/player-details/ExpertRanksLine";
import {
  PlayerDetailsCard,
  type DetailsLeague,
  type DetailsPlayer,
} from "@/features/player-details/PlayerDetailsCard";
import { compact, teamCode } from "@/lib/format";
import { injuryOf, SEVERITY_TONE } from "@/lib/injury";
import { waiverLabel } from "@/lib/waivers";
import { useChosenRow } from "@/hooks/useChosenRow";

export type PlayerRow = {
  player: DetailsPlayer & { playerId: string };
  /** Shown only in a list with a bar. */
  count?: number;
  /** The leagues in view. */
  leagues: DetailsLeague[];
};

export type Direction = "add" | "drop";

/** Which leagues get a chip: where the player can be got, or where they are yours. */
export type Chips = "open" | "yours";

const TONE = {
  add: {
    sign: "+",
    count: "text-being-added",
    bar: "left-0 border-being-added",
    glow: "bg-linear-to-r via-being-added/10",
  },
  drop: {
    sign: "−",
    count: "text-being-dropped",
    bar: "right-0 border-being-dropped",
    glow: "bg-linear-to-l via-being-dropped/10",
  },
};

const UNCHECKED = "border border-dashed border-unchecked text-muted-foreground";

type Chip = { text: string; said: string; tone: string };

function openChip({ meta, league, state }: DetailsLeague): Chip | null {
  const { code } = meta;
  if (state?.state === "freeAgent")
    return {
      text: code,
      said: `open in ${league.name}`,
      tone: "bg-add-now-cell text-add-now-cell-foreground dark:bg-add-now/15 dark:text-add-now",
    };
  if (state?.state !== "waivers") return null;
  const day = state.clearsAt && waiverLabel(state.clearsAt).day;
  return {
    text: `${code} ${day || "waivers"}`,
    said: `on waivers in ${league.name}${day ? ` until ${day}` : ""}`,
    tone: "bg-wait-cell text-wait-cell-foreground dark:bg-wait/15 dark:text-wait",
  };
}

function yoursChip({ meta, league, state }: DetailsLeague): Chip | null {
  return state?.state === "mine"
    ? {
        text: meta.code,
        said: `yours in ${league.name}`,
        tone: "bg-secondary text-secondary-foreground",
      }
    : null;
}

function chipOf(chips: Chips, l: DetailsLeague): Chip | null {
  // A taken player whose roster failed may be yours, which only matters where "yours" is shown.
  const unchecked =
    l.state?.state === "unknown" || (chips === "yours" && l.mineUnchecked);
  if (unchecked)
    return {
      text: l.meta.code,
      said: `couldn't check ${l.league.name}`,
      tone: UNCHECKED,
    };
  return chips === "open" ? openChip(l) : yoursChip(l);
}

function LeagueChipsOf({
  chips,
  leagues,
}: {
  chips: Chips;
  leagues: DetailsLeague[];
}) {
  return (
    <span className="flex flex-wrap justify-end gap-[5px]">
      {leagues.map((l) => {
        const chip = chipOf(chips, l);
        return chip ? (
          <span
            key={l.key}
            className={`rounded-[5px] px-[7px] text-[12.5px] leading-[22px] font-semibold whitespace-nowrap ${chip.tone}`}
          >
            <span aria-hidden="true">{chip.text}</span>
            <span className="sr-only">{`, ${chip.said}`}</span>
          </span>
        ) : null;
      })}
    </span>
  );
}

function Name({ player, age }: { player: PlayerRow["player"]; age?: boolean }) {
  const injury = injuryOf(player.injuryStatus);
  return (
    <span className="type-name min-w-0 text-foreground">
      {/* Spacing trails each part, so a part that wraps lines up with the name. */}
      <span className="mr-0.5">{player.fullName}</span>
      {/* The spaces let the details wrap before the name does. */}{" "}
      <span className="mr-0.5 text-[13px] font-medium whitespace-nowrap text-muted-foreground">
        {`${player.position} ${teamCode(player.nflTeam)}`}
        {age && player.age != null && `, age ${player.age}`}
      </span>{" "}
      {injury && (
        <span
          className={`text-[13px] font-medium whitespace-nowrap ${SEVERITY_TONE[injury.severity]}`}
        >
          {injury.label}
        </span>
      )}
    </span>
  );
}

// Decoration only: the number beside it carries the meaning.
function Heat({ direction, share }: { direction: Direction; share: number }) {
  const { bar, glow } = TONE[direction];
  return (
    <span
      aria-hidden="true"
      data-testid="heat"
      className={`pointer-events-none absolute inset-y-0 border-b-[3px] ${bar}`}
      style={{ width: `${Math.max(3, share * 100)}%` }}
    >
      <span
        className={`absolute inset-0 from-transparent to-transparent [mask-image:linear-gradient(transparent,black_90%)] ${glow}`}
      />
    </span>
  );
}

type RowsProps = {
  rows: PlayerRow[];
  chips: Chips;
  /** A bar and a count on each row; `max` is the count a full-width bar stands for. */
  heat?: { direction: Direction; max: number };
  /** Says each player's age after their NFL team, when known. */
  age?: boolean;
};

function Count({ direction, count }: { direction: Direction; count: number }) {
  const { sign, count: tone } = TONE[direction];
  return (
    <span className={`type-number ${tone}`}>{`${sign}${compact(count)}`}</span>
  );
}

export function PlayerRows({ rows, chips, heat, age }: RowsProps) {
  const [chosen, choose] = useChosenRow();
  const id = useId();
  return (
    <ul>
      {rows.map(({ player, count, leagues }) => {
        const open = chosen === player.playerId;
        const detailsId = `${id}-${player.playerId}`;
        return (
          <li key={player.playerId} className="relative border-t border-border">
            <div className="relative">
              {heat && count !== undefined && (
                <Heat direction={heat.direction} share={count / heat.max} />
              )}
              <button
                type="button"
                aria-expanded={open}
                aria-controls={open ? detailsId : undefined}
                onClick={(e) => choose(player.playerId, e.currentTarget)}
                className="relative flex w-full flex-col gap-0.5 px-4 pt-3 pb-[13px] text-left"
              >
                {/* Two lines of their own, so wide chips never squeeze the name. */}
                <span className="flex items-center justify-between gap-3">
                  <Name player={player} age={age} />
                  {heat && count !== undefined && (
                    <Count direction={heat.direction} count={count} />
                  )}
                </span>
                <span className="flex items-center justify-between gap-3">
                  <span className="min-w-0 text-sm text-muted-foreground [&_b]:font-semibold [&_b]:text-foreground">
                    <ExpertRanksLine player={player} />
                  </span>
                  <span className="ml-auto">
                    <LeagueChipsOf chips={chips} leagues={leagues} />
                  </span>
                </span>
              </button>
            </div>
            {open && (
              <div id={detailsId} className="px-4 py-2">
                <PlayerDetailsCard player={player} leagues={leagues} />
              </div>
            )}
          </li>
        );
      })}
    </ul>
  );
}
