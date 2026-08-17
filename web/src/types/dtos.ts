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
};

export type Team = {
  teamId: string; // e.g., "r1"
  name: string; // e.g., "Team 1"
  owner: string; // e.g., "Alice"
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

export type PlayerOwnershipEntry = {
  provider: string;
  leagueId: string;
  leagueName?: string | null;
  teamId?: string | null;
  teamName?: string | null;
  ownerName?: string | null;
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
  injuryStatus?: string | null;
  byeWeek?: number | null;
  age?: number | null;
  yearsExperience?: number | null;
};

export type TrendingPlayer = {
  player: PlayerDetail;
  activityCount: number;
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
