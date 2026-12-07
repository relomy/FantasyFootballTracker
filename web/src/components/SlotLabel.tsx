import { slotLabel } from "@/lib/rosterSlot";
import type { RosterSlot } from "@/types/dtos";

/** The label for a roster slot; nothing at all when the slot is unknown. */
export function SlotLabel({ slot }: { slot?: RosterSlot }) {
  const label = slotLabel(slot);
  if (!label) return null;
  return <span className="text-xs text-muted-foreground">{label}</span>;
}
