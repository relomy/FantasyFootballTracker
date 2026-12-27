import { panelOf } from "@/lib/expertPanels";
import type { ExpertPanel, FaabRange } from "@/types/dtos";

/** An Expert panel's suggested FAAB bid, naming the panel; undefined when it gave none. */
export function faabText(panel: ExpertPanel, faab: FaabRange | undefined) {
  if (!faab) return undefined;
  const { label, plural } = panelOf(panel);
  return `${label} ${plural ? "suggest" : "suggests"} ${faab.high === 0 ? "bidding nothing" : range(faab)}`;
}

/** The same bid where the panel is already named above it. */
export function suggestedBidText(panel: ExpertPanel, faab?: FaabRange) {
  if (!faab || faab.high === 0) return faabText(panel, faab);
  return `Suggested bid ${range(faab)}`;
}

const range = ({ low, high }: FaabRange) =>
  low === high ? `${low}` : `${low}–${high}`;
