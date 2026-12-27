import type { ExpertPanel } from "@/types/dtos";

/**
 * Everything the view knows about one Expert panel. `label` names it on screen. `verb` agrees with
 * the label ("Footballers have"). `capped`: it sends the top of a longer list, so the view states
 * the cut. `needsKey`: it has an API key to configure, so "not configured" can be told as such.
 */
type PanelInfo = {
  value: ExpertPanel;
  label: string;
  plural: boolean;
  capped: boolean;
  needsKey: boolean;
};

// Keyed by panel, so a new Expert panel cannot be added without its row here.
const PANELS: Record<ExpertPanel, PanelInfo> = {
  fantasyFootballers: {
    value: "fantasyFootballers",
    label: "Footballers",
    plural: true,
    capped: false,
    needsKey: false,
  },
  fantasyPros: {
    value: "fantasyPros",
    label: "FantasyPros",
    plural: false,
    capped: true,
    needsKey: true,
  },
};

/** In switcher order. */
export const EXPERT_PANELS: PanelInfo[] = [
  PANELS.fantasyFootballers,
  PANELS.fantasyPros,
];

export const DEFAULT_PANEL: ExpertPanel = "fantasyFootballers";

export const panelOf = (panel: ExpertPanel) => PANELS[panel];

export const otherPanelOf = (panel: ExpertPanel): ExpertPanel =>
  panel === "fantasyPros" ? "fantasyFootballers" : "fantasyPros";
