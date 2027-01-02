import { Fragment, type ReactNode } from "react";
import { panelOf } from "@/lib/expertPanels";
import type { ExpertPanel } from "@/types/dtos";
import {
  useExpertRanks,
  type ExpertRank,
  type ExpertRanks,
} from "./useExpertRanks";
import { StaleMark } from "./StaleMark";

const ORDER: ExpertPanel[] = ["fantasyPros", "fantasyFootballers"];

const labels = (panels: ExpertPanel[]) =>
  panels.map((p) => panelOf(p).label).join(" or ");

// A panel with no ranks to read, named the way a failed one is.
function missingText(panel: ExpertPanel, state: ExpertRank["state"]) {
  const { label } = panelOf(panel);
  if (state === "notOut") return `${label} not out yet`;
  if (state === "notSetUp") return `${label} not set up`;
  return state === "offseason" ? `No ${label} ranks in the offseason` : null;
}

// What to say of the panels that neither rank the player nor failed.
function withoutRanks(ranks: ExpertRanks): string[] {
  const [first, second] = ORDER.map((p) => ranks[p].state);
  if (first === second) {
    if (first === "unranked") return ["Not ranked by experts"];
    if (first === "notOut") return ["Expert ranks not out yet"];
    if (first === "offseason") return ["No expert ranks in the offseason"];
  }
  const missing = ORDER.flatMap((p) => missingText(p, ranks[p].state) ?? []);
  if (missing.length === 0) return [];
  // The other panel was read, and that is worth saying beside one that wasn't.
  const unranked = ORDER.filter((p) => ranks[p].state === "unranked").map(
    (p) => {
      const { label, plural } = panelOf(p);
      return `Not ranked by ${plural ? "the " : ""}${label}`;
    },
  );
  return [...unranked, ...missing];
}

/** One panel's rank of a player, marked when it is stale. */
export function PanelRank({
  panel,
  rank: { rank, stale },
}: {
  panel: ExpertPanel;
  rank: Extract<ExpertRank, { state: "ranked" }>;
}) {
  const said = (
    <>
      {panelOf(panel).label} <b>{rank}</b>
    </>
  );
  return stale ? <StaleMark>{said}</StaleMark> : said;
}

/** The line's parts; none while nothing can be said yet. */
function parts(ranks: ExpertRanks): ReactNode[] {
  const said: ReactNode[] = ORDER.flatMap((panel) => {
    const rank = ranks[panel];
    return rank.state === "ranked"
      ? [<PanelRank key={panel} panel={panel} rank={rank} />]
      : [];
  });
  said.push(...withoutRanks(ranks));
  const unchecked = ORDER.filter((p) => ranks[p].state === "unchecked");
  if (unchecked.length > 0) {
    const lead = said.length > 0 ? "couldn't" : "Couldn't";
    said.push(`${lead} check ${labels(unchecked)}`);
  }
  return said;
}

/** The line for ranks already read, for a caller that decides by them whether to show it. */
export function ExpertRanksText({ ranks }: { ranks: ExpertRanks }) {
  const said = parts(ranks);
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

/**
 * Each Expert panel's own rank of a player on one line, the panels named separately. Says nothing
 * that reads as unranked while a panel is still loading.
 */
export function ExpertRanksLine({
  player,
}: {
  player: { playerId?: string; position: string };
}) {
  return <ExpertRanksText ranks={useExpertRanks(player)} />;
}
