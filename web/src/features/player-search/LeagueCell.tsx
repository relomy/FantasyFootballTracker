import { leagueStatus } from "@/features/player-details/leagueStatus";
import { textOf, type LeagueState } from "@/lib/ownershipStates";
import type { Standing } from "@/features/standing/useStandings";
import { waiverLabel } from "@/lib/waivers";
import { cn } from "@/lib/utils";

// `relative` keeps the screen-reader text inside the table's sideways scroll.
const CELL =
  "relative flex h-8 min-w-0 items-center justify-center rounded-[7px] text-[13px] font-[620] [font-stretch:82%]";

type Look = { text: string; full?: string; tone: string };

const QUIET = "text-muted-foreground";

function look(s: LeagueState, mineUnchecked: boolean): Look {
  switch (s.state) {
    case "freeAgent":
      return {
        text: "Add",
        tone: "bg-add-now-cell text-add-now-cell-foreground",
      };
    case "waivers": {
      const { day, full } = waiverLabel(s.clearsAt);
      return {
        text: day ?? "Claim",
        full,
        tone: "bg-wait-cell text-wait-cell-foreground",
      };
    }
    case "mine":
      return {
        text: "Yours",
        tone: "bg-yours-cell text-yours-cell-foreground",
      };
    case "owned":
      return {
        text: "Taken",
        full: mineUnchecked ? leagueStatus(s, true) : undefined,
        tone: QUIET,
      };
    case "noRosterSlot":
      return { text: "No slot", tone: QUIET };
    case "unknown":
      return {
        text: "Unknown",
        // The row text names why, when the server said.
        full: textOf(s).row,
        // The longest word: narrower, so it clears the outline in a 50px column.
        tone: `border border-dashed border-unchecked text-xs [font-stretch:72%] ${QUIET}`,
      };
  }
}

/** One league's column for one player. */
export function LeagueCell({
  league,
  state,
  mineUnchecked,
}: Standing & { league: string }) {
  const shown = state && look(state, mineUnchecked);
  return (
    <span
      data-cell
      title={shown?.full}
      className={cn(CELL, shown ? shown.tone : "animate-pulse bg-muted")}
    >
      <span className="sr-only">{league}: </span>
      {!shown && <span className="sr-only">Checking</span>}
      {shown && !shown.full && shown.text}
      {shown?.full && (
        <>
          <span aria-hidden="true">{shown.text}</span>
          <span className="sr-only">{shown.full}</span>
        </>
      )}
    </span>
  );
}
