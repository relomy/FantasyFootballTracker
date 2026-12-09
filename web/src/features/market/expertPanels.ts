import type { ExpertPanel } from "@/types/dtos";

/** The switcher's labels; the subtitle names a panel in full. */
export const EXPERT_PANELS = [
  { value: "fantasyPros", label: "FPros", fullName: "FantasyPros" },
  {
    value: "fantasyFootballers",
    label: "FFBs",
    fullName: "The Fantasy Footballers",
  },
] satisfies { value: ExpertPanel; label: string; fullName: string }[];

export const DEFAULT_PANEL: ExpertPanel = "fantasyPros";

export const fullNameOf = (panel: ExpertPanel) =>
  EXPERT_PANELS.find((p) => p.value === panel)?.fullName ?? panel;
