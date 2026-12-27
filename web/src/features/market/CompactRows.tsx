import { useState } from "react";
import { Link } from "react-router-dom";
import { compact, playerLink, teamCode } from "@/lib/format";
import { injuryOf } from "@/lib/injury";
import type { PlayerDetail } from "@/types/dtos";
import type { Direction } from "@/features/player-rows/PlayerRows";

/** One thing a compact row says about the leagues. */
export type Note = {
  text: string;
  tone: "open" | "wait" | "yours" | "quiet";
};

export type CompactRow = {
  player: PlayerDetail;
  count: number;
  notes: Note[];
};

const TONES: Record<Note["tone"], string> = {
  open: "text-add-now",
  wait: "text-wait",
  yours: "text-yours",
  quiet: "text-muted-foreground",
};

const SHOWN = 8;

function Row({ row, direction }: { row: CompactRow; direction: Direction }) {
  const { player, count, notes } = row;
  const injury = injuryOf(player.injuryStatus);
  return (
    <li className="min-w-0 border-t border-border">
      <Link
        to={playerLink(player.playerId)}
        className="flex h-full justify-between gap-2 py-[9px] text-[14.5px]"
      >
        <span className="min-w-0 leading-tight font-[560] break-words [font-stretch:88%]">
          {player.fullName}
          <span className="block text-[13px] font-[450] text-muted-foreground">
            {`${player.position} ${teamCode(player.nflTeam)}${injury ? `, ${injury.label}` : ""}`}
          </span>
          {notes.map((n) => (
            <span
              key={n.text}
              className={`block text-[13px] font-[450] ${TONES[n.tone]}`}
            >
              {n.text}
            </span>
          ))}
        </span>
        <span
          className={`font-[650] [font-stretch:80%] ${direction === "add" ? "text-being-added" : "text-being-dropped"}`}
        >
          {`${direction === "add" ? "+" : "−"}${compact(count)}`}
        </span>
      </Link>
    </li>
  );
}

/** Two columns of players, the first eight until asked for all. */
export function CompactRows({
  rows,
  direction,
}: {
  rows: CompactRow[];
  direction: Direction;
}) {
  const [all, setAll] = useState(false);
  const shown = all ? rows : rows.slice(0, SHOWN);
  return (
    <>
      <ul className="grid grid-cols-2 gap-x-[18px]">
        {shown.map((row) => (
          <Row key={row.player.playerId} row={row} direction={direction} />
        ))}
      </ul>
      {rows.length > SHOWN && (
        <button
          type="button"
          aria-expanded={all}
          onClick={() => setAll((was) => !was)}
          className="mt-2 min-h-11 text-[14.5px] font-semibold text-foreground"
        >
          {all ? "Show fewer" : `Show all ${rows.length}`}
        </button>
      )}
    </>
  );
}
