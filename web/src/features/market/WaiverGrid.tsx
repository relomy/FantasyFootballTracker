import { Link } from "react-router-dom";
import { playerLink } from "@/lib/format";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type { WaiverRankEntry, WaiverRanking } from "@/types/dtos";
import { cellOf, type CellState, type MyTeams } from "./waiverCell";

const MUTED = "bg-card/60 text-muted-foreground";
const TONES: Record<CellState, string> = {
  freeAgent: "bg-add-now-cell text-add-now-cell-foreground",
  waivers: "bg-wait-cell text-wait-cell-foreground",
  mine: "bg-yours-cell text-yours-cell-foreground",
  unknown: "border border-dashed border-unchecked text-muted-foreground",
  owned: MUTED,
  noRosterSlot: MUTED,
};

const CELL =
  "block h-full min-h-[46px] min-w-0 rounded-[7px] py-1.5 pr-0.5 pl-1.5 leading-[1.12] lg:min-h-[50px] lg:pl-[11px]";

// Long names get a narrower, smaller face; they wrap only between words and are never cut off.
const nameSize = (name: string) => {
  if (name.length > 11) return "text-[11.5px] [font-stretch:62%]";
  if (name.length > 8) return "text-[12.6px] [font-stretch:62%]";
  return "";
};

type CellProps = {
  entry: WaiverRankEntry;
  leagues: LabelledLeague[];
  mine: MyTeams;
};

function Cell({ entry, leagues, mine }: CellProps) {
  const { state, name, line, said } = cellOf(entry, leagues, mine);
  const body = (
    <>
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
    </>
  );
  const className = `${CELL} ${TONES[state]}`;
  return entry.player ? (
    <Link
      to={playerLink(entry.player.playerId)}
      data-state={state}
      className={className}
    >
      {body}
    </Link>
  ) : (
    <div data-state={state} className={className}>
      {body}
    </div>
  );
}

/** A position with no players to list says why, in the place the first one would be. */
function Gap({ ranking }: { ranking: WaiverRanking }) {
  const [text, tone] =
    ranking.state === "unavailable"
      ? ["Didn't load", "border border-dashed border-unchecked"]
      : ranking.state === "notPublished"
        ? ["Not out yet", ""]
        : ["None ranked", ""];
  return (
    <li className={`${CELL} text-[12.5px] text-muted-foreground ${tone}`}>
      {text}
    </li>
  );
}

const rowsOf = (ranking: WaiverRanking) =>
  ranking.state === "ready" ? ranking.entries : [];

/** One column per position, in the Expert panel's order, with their rows lined up. */
export function WaiverGrid({
  positions,
  leagues,
  mine,
}: {
  positions: WaiverRanking[];
  leagues: LabelledLeague[];
  mine: MyTeams;
}) {
  const rows = Math.max(1, ...positions.map((r) => rowsOf(r).length));
  return (
    <div
      className="-mx-1 grid auto-rows-auto gap-x-1 gap-y-1 lg:gap-x-1.5 lg:gap-y-1.5"
      style={{
        gridTemplateColumns: `repeat(${positions.length}, minmax(0, 1fr))`,
      }}
    >
      {positions.map((ranking) => (
        <section
          key={ranking.position}
          aria-label={ranking.position}
          className="grid min-w-0 grid-rows-subgrid"
          style={{ gridRow: `span ${rows + 1}` }}
        >
          <h2 className="pb-1 text-center text-[15px] font-bold text-heading [font-stretch:80%]">
            {ranking.position}
          </h2>
          <ol
            className="grid min-w-0 grid-rows-subgrid"
            style={{ gridRow: `span ${rows}` }}
          >
            {rowsOf(ranking).map((entry) => (
              <li key={entry.waiverRank} className="min-w-0">
                <Cell entry={entry} leagues={leagues} mine={mine} />
              </li>
            ))}
            {rowsOf(ranking).length === 0 && <Gap ranking={ranking} />}
          </ol>
        </section>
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
