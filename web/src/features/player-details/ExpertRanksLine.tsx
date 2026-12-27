import { Fragment, type ReactNode } from "react";
import { panelOf } from "@/lib/expertPanels";
import type { ExpertPanel } from "@/types/dtos";
import { useExpertRanks, type ExpertRanks } from "./useExpertRanks";

const ORDER: ExpertPanel[] = ["fantasyPros", "fantasyFootballers"];

const labels = (panels: ExpertPanel[]) =>
  panels.map((p) => panelOf(p).label).join(" or ");

/** The line's parts; none while nothing can be said yet. */
function parts(ranks: ExpertRanks): ReactNode[] {
  const said: ReactNode[] = ORDER.flatMap((panel) => {
    const rank = ranks[panel];
    return rank.state === "ranked"
      ? [
          <Fragment key={panel}>
            {panelOf(panel).label} <b>{rank.rank}</b>
          </Fragment>,
        ]
      : [];
  });
  const unchecked = ORDER.filter((p) => ranks[p].state === "unchecked");
  if (unchecked.length > 0) {
    const lead = said.length > 0 ? "couldn't" : "Couldn't";
    said.push(`${lead} check ${labels(unchecked)}`);
  }
  if (said.length === 0 && ORDER.every((p) => ranks[p].state === "unranked")) {
    said.push("Not ranked by experts");
  }
  return said;
}

/**
 * Each Expert panel's own rank of a player on one line, the panels named separately. Says nothing
 * that reads as unranked while a panel is still loading.
 */
export function ExpertRanksLine({
  player,
}: {
  player: { playerId?: string; position: string };
}) {
  const said = parts(useExpertRanks(player));
  if (said.length === 0) return null;
  return (
    <span>
      {said.map((part, i) => (
        // oxlint-disable-next-line react/no-array-index-key -- a fixed, append-only list
        <Fragment key={i}>
          {i > 0 && ", "}
          {part}
        </Fragment>
      ))}
    </span>
  );
}
