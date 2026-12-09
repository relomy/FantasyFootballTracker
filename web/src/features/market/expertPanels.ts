import type { ExpertPanel } from "@/types/dtos";

/**
 * Everything the view knows about one Expert panel. `label` is the switcher's; the subtitle and the
 * player link name a panel in full. `capped`: it sends the top of a longer list, so the view states
 * the cut. `needsKey`: it has an API key to configure, so "not configured" can be told as such.
 * `faab`: it can give a FAAB range, so its rows keep room for one.
 */
type PanelInfo = {
  value: ExpertPanel;
  label: string;
  fullName: string;
  capped: boolean;
  needsKey: boolean;
  faab: boolean;
};

// Keyed by panel, so a new Expert panel cannot be added without its row here.
const PANELS: Record<ExpertPanel, PanelInfo> = {
  fantasyPros: {
    value: "fantasyPros",
    label: "FPros",
    fullName: "FantasyPros",
    capped: true,
    needsKey: true,
    faab: false,
  },
  fantasyFootballers: {
    value: "fantasyFootballers",
    label: "FFBs",
    fullName: "The Fantasy Footballers",
    capped: false,
    needsKey: false,
    faab: true,
  },
};

/** In switcher order. */
export const EXPERT_PANELS: PanelInfo[] = [
  PANELS.fantasyPros,
  PANELS.fantasyFootballers,
];

export const DEFAULT_PANEL: ExpertPanel = "fantasyPros";

export const panelOf = (panel: ExpertPanel) => PANELS[panel];

export const fullNameOf = (panel: ExpertPanel) => panelOf(panel).fullName;
