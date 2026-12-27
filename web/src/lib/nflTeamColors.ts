/* oxlint-disable local/no-raw-colour -- NFL team colours are data about the teams, not theme
   tokens. They are decoration only: the team code is always written beside the stripe. */
export const NFL_TEAM_COLORS: Record<string, string> = {
  ARI: "#c83a5a",
  ATL: "#d8304a",
  BAL: "#6a55c8",
  BUF: "#2f6fe0",
  CAR: "#1a9be0",
  CHI: "#e0622a",
  CIN: "#fb6a1e",
  CLE: "#e8571c",
  DAL: "#8fa3b8",
  DEN: "#fb6a1e",
  DET: "#2a94dc",
  GB: "#ffb612",
  HOU: "#d8344a",
  IND: "#3a74d0",
  JAX: "#109aa8",
  KC: "#e8384f",
  LAC: "#2aa0ea",
  LAR: "#3f73e8",
  LV: "#b4bbc0",
  MIA: "#12a5ae",
  MIN: "#7d4fd0",
  NE: "#d8344a",
  NO: "#d3bc8d",
  NYG: "#3f63d8",
  NYJ: "#2c9c68",
  PHI: "#1f8a8f",
  PIT: "#ffb612",
  SEA: "#69be28",
  SF: "#d8342a",
  TB: "#e0342e",
  TEN: "#5aa4e8",
  WAS: "#ffb612",
};

// ESPN's spellings of the same teams.
const ALIASES: Record<string, string> = { WSH: "WAS", JAC: "JAX" };

/** The team code in one spelling, whichever provider sent it. */
export const canonicalNflTeam = (code: string): string => ALIASES[code] ?? code;

/** The stripe colour for an NFL team code; null (a neutral stripe) for none or an unknown code. */
export const nflTeamColor = (code: string): string | null =>
  NFL_TEAM_COLORS[canonicalNflTeam(code)] ?? null;
