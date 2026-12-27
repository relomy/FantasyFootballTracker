import { Fragment, type ReactNode } from "react";
import type { StandingOf } from "@/features/standing/useStandings";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { WaiverRankEntry, WaiverRanking } from "@/types/dtos";
import { cellOf, type CellState } from "./waiverCell";

const MUTED = "bg-card/60 text-muted-foreground";
const TONES: Record<CellState, string> = {
  freeAgent: "bg-add-now-cell text-add-now-cell-foreground",
  waivers: "bg-wait-cell text-wait-cell-foreground",
  mine: "bg-yours-cell text-yours-cell-foreground",
  unknown: "border border-dashed border-unchecked text-muted-foreground",
  owned: MUTED,
  noRosterSlot: MUTED,
  pending: MUTED,
};

const CELL =
  "block h-full min-h-[46px] w-full min-w-0 rounded-[7px] py-1.5 pr-0.5 pl-1.5 text-left leading-[1.12] lg:min-h-[50px] lg:pl-[11px]";

// Long names get a narrower, smaller face; they wrap only between words and are never cut off.
const nameSize = (name: string) => {
  if (name.length > 11) return "text-[11.5px] [font-stretch:62%]";
  if (name.length > 8) return "text-[12.6px] [font-stretch:62%]";
  return "";
};

/** What choosing a cell does; `detailsId` names the element the chosen one's details are in. */
type Choosing = {
  chosen?: string;
  onChoose: (waiverRank: string, button: HTMLElement) => void;
  detailsId: string;
};

type CellProps = Choosing & {
  entry: WaiverRankEntry;
  leagues: LabelledLeague[];
  standingOf: StandingOf<WaiverRankEntry>;
};

function Cell({
  entry,
  leagues,
  standingOf,
  chosen,
  onChoose,
  detailsId,
}: CellProps) {
  const { state, name, line, said } = cellOf(entry, leagues, standingOf);
  const open = chosen === entry.waiverRank;
  return (
    <button
      type="button"
      data-state={state}
      aria-expanded={open}
      aria-controls={open ? detailsId : undefined}
      onClick={(e) => onChoose(entry.waiverRank, e.currentTarget)}
      className={`${CELL} ${TONES[state]} ${open ? "outline-2 outline-heading outline-solid" : ""}`}
    >
      <span className="sr-only">{said}</span>
      <span
        aria-hidden="true"
        className={`type-cell block lg:text-base lg:[font-stretch:84%] ${nameSize(name)}`}
      >
        {name}
      </span>
      <span
        aria-hidden="true"
        className="block text-[12.5px] font-medium [font-stretch:80%]"
      >
        {line}
      </span>
    </button>
  );
}

/** A position with no players to list says why, in the place the first one would be. */
function Gap({ ranking, column }: { ranking: WaiverRanking; column: number }) {
  const [text, tone] =
    ranking.state === "unavailable"
      ? ["Didn't load", "border border-dashed border-unchecked"]
      : ranking.state === "notPublished"
        ? ["Not out yet", ""]
        : ["None ranked", ""];
  return (
    <li
      className={`${CELL} pointer-events-auto text-[12.5px] text-muted-foreground ${tone}`}
      style={{ gridColumn: column, gridRow: 1 }}
    >
      {text}
    </li>
  );
}

const rowsOf = (ranking: WaiverRanking) =>
  ranking.state === "ready" ? ranking.entries : [];

// Sections overlap across every column so that one row, the details, can span them all; only
// their cells take the pointer.
const SPAN =
  "pointer-events-none col-span-full grid grid-cols-subgrid grid-rows-subgrid";

function Column({
  ranking,
  column,
  total,
  chosenRow,
  below,
  ...cell
}: Choosing & {
  ranking: WaiverRanking;
  column: number;
  total: number;
  chosenRow: number;
  below?: ReactNode;
  leagues: LabelledLeague[];
  standingOf: StandingOf<WaiverRankEntry>;
}) {
  const entries = rowsOf(ranking);
  // Rows under the chosen one move down to make room for its details.
  const shifted = (row: number) => row + 1 + (below && row > chosenRow ? 1 : 0);
  return (
    <section
      aria-label={ranking.position}
      className={SPAN}
      style={{ gridRow: `1 / span ${total}` }}
    >
      <h2
        className="pb-1 text-center text-[15px] font-bold text-heading [font-stretch:80%]"
        style={{ gridColumn: column, gridRow: 1 }}
      >
        {ranking.position}
      </h2>
      <ol className={SPAN} style={{ gridRow: `2 / span ${total - 1}` }}>
        {entries.map((entry, row) => (
          <Fragment key={entry.waiverRank}>
            <li
              className="pointer-events-auto min-w-0"
              style={{ gridColumn: column, gridRow: shifted(row) }}
            >
              <Cell entry={entry} {...cell} />
            </li>
            {below && entry.waiverRank === cell.chosen && (
              <li
                id={cell.detailsId}
                className="pointer-events-auto col-span-full mt-0.5 mb-1.5 min-w-0"
                style={{ gridRow: row + 2 }}
              >
                {below}
              </li>
            )}
          </Fragment>
        ))}
        {entries.length === 0 && <Gap ranking={ranking} column={column} />}
      </ol>
    </section>
  );
}

/** One column per position, in the Expert panel's order, with their rows lined up. */
export function WaiverGrid({
  positions,
  below,
  ...shared
}: Choosing & {
  positions: WaiverRanking[];
  leagues: LabelledLeague[];
  standingOf: StandingOf<WaiverRankEntry>;
  /** Full width under the chosen cell's row. */
  below?: ReactNode;
}) {
  const rows = Math.max(1, ...positions.map((r) => rowsOf(r).length));
  const chosenRow = Math.max(
    -1,
    ...positions.map((r) =>
      rowsOf(r).findIndex((e) => e.waiverRank === shared.chosen),
    ),
  );
  const total = rows + 1 + (below ? 1 : 0);
  return (
    <div
      className="-mx-1 grid gap-x-1 gap-y-1 lg:gap-x-1.5 lg:gap-y-1.5"
      style={{
        gridTemplateColumns: `repeat(${positions.length}, minmax(0, 1fr))`,
        gridTemplateRows: `repeat(${total}, auto)`,
      }}
    >
      {positions.map((ranking, i) => (
        <Column
          key={ranking.position}
          ranking={ranking}
          column={i + 1}
          total={total}
          chosenRow={chosenRow}
          below={below}
          {...shared}
        />
      ))}
    </div>
  );
}

const KEY: [string, string][] = [
  ["Add now", "bg-add-now-cell"],
  ["On waivers", "bg-wait-cell"],
  ["Yours", "bg-yours-cell"],
  ["Taken or no slot", "border border-input bg-card/60"],
];

/** What each cell colour means; "Couldn't check" only when a cell is outlined so. */
export function WaiverKey({ showUnchecked }: { showUnchecked: boolean }) {
  const key: [string, string][] = showUnchecked
    ? [...KEY, ["Couldn't check", "border border-dashed border-unchecked"]]
    : KEY;
  return (
    <ul
      aria-label="Key"
      className="mt-3.5 flex flex-wrap gap-x-3.5 gap-y-1.5 text-[13.5px] text-muted-foreground"
    >
      {key.map(([label, swatch]) => (
        <li key={label} className="flex items-center gap-1.5">
          <span
            aria-hidden="true"
            className={`size-[13px] rounded-[4px] ${swatch}`}
          />
          {label}
        </li>
      ))}
    </ul>
  );
}
