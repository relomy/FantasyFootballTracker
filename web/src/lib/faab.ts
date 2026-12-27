import { panelOf } from "@/lib/expertPanels";
import type { ExpertPanel, FaabRange } from "@/types/dtos";

/** An Expert panel's suggested FAAB bid, naming the panel; undefined when it gave none. */
export function faabText(panel: ExpertPanel, faab: FaabRange | undefined) {
  if (!faab) return undefined;
  const { label, plural } = panelOf(panel);
  const { low, high } = faab;
  const bid = low === high ? `${low}` : `${low}–${high}`;
  return `${label} ${plural ? "suggest" : "suggests"} ${high === 0 ? "bidding nothing" : bid}`;
}
