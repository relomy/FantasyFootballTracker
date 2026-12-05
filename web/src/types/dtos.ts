// Keep these lean; we’ll auto-generate from OpenAPI later.

export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errorType?: string;
};

// Configured league exposed by GET /api/leagues (enriched picker source).
// name falls back to the id and season is null when provider enrichment fails.
export type ConfiguredLeague = {
  provider: string;
  leagueId: string;
  name: string;
  season: number | null;
};

// League
export type League = {
  leagueId: string;
  name: string;
  season: number;
  platform: string; // "sleeper"
  sport: string; // "nfl"
};

// Roster shapes (for later steps)
export type Player = {
  playerId: string;
  fullName: string;
  position: string;
  nflTeam: string;
  // Injury status code (GLOSSARY.md "Injury status"); null or absent when healthy.
  injuryStatus?: string | null;
};

export type Team = {
  teamId: string; // e.g., "r1"
  name: string; // e.g., "Team 1"
  owner: string; // e.g., "Alice"
  // True only when a configured identity matches this team. False is neutral, never "not yours".
  ownedByMe: boolean;
};

export type TeamWithPlayers = {
  team: Team;
  players: Player[];
};

export type Roster = {
  leagueId: string;
  teams: TeamWithPlayers[];
};

// Waivers (for later steps)
export type WaiverEntry = {
  playerAdded: Player | null;
  playerDropped: Player | null;
  status: "claimed" | "pending";
  addedByTeamId: string | null;
  addedByTeamName?: string | null;
  addedByOwnerId?: string | null; // new!
  bidAmount?: number | null;
};

// The server's League availability verdict for one league (GLOSSARY.md). `reason` comes only with unknown.
export type LeagueAvailability =
  | { state: "owned" }
  | { state: "free" }
  | { state: "unknown"; reason: "unavailableLeague" | "incompleteRoster" };

export type PlayerOwnershipEntry = {
  provider: string;
  leagueId: string;
  leagueName?: string | null;
  // The team fields are set only when leagueAvailability is owned.
  teamId?: string | null;
  teamName?: string | null;
  ownerName?: string | null;
  // True only when a configured identity matches the owning team. Stays on the wire (ADR-0005
  // decision 5), but the web decides "mine" from the Viewing-as team, never from this flag.
  ownedByMe: boolean;
  leagueAvailability: LeagueAvailability;
};

export type PlayerOwnership = {
  playerId: string;
  fullName: string;
  ownerships: PlayerOwnershipEntry[];
};

// Full per-player detail: PlayerLite search fields plus Tier-1 enrichment.
// Mirrors FantasyFootball.Application.Players.PlayerDetail.
export type PlayerDetail = {
  playerId: string;
  fullName: string;
  position: string;
  nflTeam: string;
  searchRank?: number | null;
  injuryStatus?: string | null; // code, e.g. "Q"; see lib/injury.ts
  byeWeek?: number | null;
  age?: number | null;
  yearsExperience?: number | null;
};

// Compact cross-league availability, scanned across all configured leagues.
// Distinct from full ownership detail (league/team/owner) at GET /api/players/{id}/ownership.
export type OwnershipAvailability =
  | "available" // owned in 0 configured leagues
  | "availableInSome" // owned in fewer than all
  | "owned" // owned in every configured league checked
  | "unknown"; // ownership data unavailable

export type LeagueRef = {
  provider: string;
  leagueId: string;
  leagueName: string;
};

export type OwnedLeagueRef = LeagueRef & {
  teamName: string | null;
};

export type OwnershipSummary = {
  availability: OwnershipAvailability;
  ownedLeagues: number;
  checkedLeagues: number;
  unavailableLeagues: number;
  ownedIn: OwnedLeagueRef[]; // leagues where rostered (with team) — powers the Owned tooltip
  availableIn: LeagueRef[]; // leagues where free — powers the Available-in-some tooltip
  asOfUtc: string | null; // ownership freshness, separate from trending freshness
};

export type TrendingPlayer = {
  player: PlayerDetail;
  activityCount: number;
  ownership: OwnershipSummary | null;
};

export type TrendingSection = {
  activityType: "add" | "drop";
  lookbackHours: number;
  limit: number;
  items: TrendingPlayer[];
  fetchedAtUtc: string | null;
  isStale: boolean;
  isUnavailable: boolean;
  isPartial: boolean;
  omittedCount: number;
  message: string | null;
};

export type TrendingPlayers = {
  query: { lookbackHours: number; limit: number };
  adds: TrendingSection;
  drops: TrendingSection;
};
