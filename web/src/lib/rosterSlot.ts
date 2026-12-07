import type { RosterSlot } from "@/types/dtos";

const LABEL: Record<Exclude<RosterSlot, "unknown">, string> = {
  starter: "Starter",
  bench: "Bench",
  reserve: "IR",
};

/** The slot's display label, or null for an unknown or absent slot (GLOSSARY.md "Roster slot"). */
export const slotLabel = (slot?: RosterSlot): string | null =>
  slot && slot !== "unknown" ? LABEL[slot] : null;
