// Keep these lean; we'll auto-generate from OpenAPI later.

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

/** Where a rostered player sits in the lineup (GLOSSARY.md "Roster slot"). */
export type RosterSlot = "starter" | "bench" | "reserve" | "unknown";

export type Known<T> = { state: "known"; value: T };
export type Unknown<R extends string> = { state: "unknown"; reason: R };
/** A decoration value that is known or unknown with a reason, never a read negative (ADR 0004). */
export type Checked<T, R extends string> = Known<T> | Unknown<R>;
/** Why a bye week could not be determined (GLOSSARY.md "Bye week"). */
export type ByeReason = "readFailed" | "teamUnmatched";

/** Why a defense rank could not be determined (GLOSSARY.md "Defense rank"). */
export type DefenseRankReason = "readFailed" | "teamUnmatched";
/** This week's NFL opponent and its rank against the player's position, 1 to 32. */
export type OpponentDefense = {
  opponent: string;
  rank: number;
  /** Fantasy points a game this defense allows to the position. */
  pointsAllowed?: number | null;
  /** The same, averaged across defenses. */
  averagePointsAllowed?: number | null;
};

/** The NFL team's first game that hasn't kicked off (GLOSSARY.md "Next matchup"). */
export type NextMatchup = {
  week: number;
  /** Counted from the current NFL week. */
  weeksAway: number;
  /** The team's bye comes first: it is then the week before `week`. */
  afterBye: boolean;
  defense: OpponentDefense;
};

/** GET /api/players/{id}/next-matchup: a null `nextMatchup` is not offered. */
export type NextMatchupAnswer = {
  nextMatchup: Checked<NextMatchup | null, DefenseRankReason> | null;
};

/** A plain code, or a roster row's known-or-unknown injury status. */
export type InjuryInput =
  string | Checked<string | null, InjuryReason> | null | undefined;

/** Why a roster player's injury status could not be determined (GLOSSARY.md "Injury status"). */
export type InjuryReason = "readFailed";

export type Player = {
  playerId: string;
  fullName: string;
  position: string;
  nflTeam: string;
  // Injury status code (GLOSSARY.md "Injury status"); null or absent when healthy or not checked
  // here. Roster rows carry it checked instead, see RosterPlayer.
  injuryStatus?: string | null;
  // Whether the player's NFL team is on its bye week this week (GLOSSARY.md "Bye week"): known, or
  // unknown with a reason. Sent on roster rows only; absent or null is "not checked here".
  byeThisWeek?: Checked<boolean, ByeReason> | null;
  // This week's NFL opponent's rank against the player's position (GLOSSARY.md "Defense rank"):
  // known (null for a bye, no team or an unranked position) or unknown with a reason. Sent on
  // roster rows and matchup starters; absent or null where the provider offers none.
  opponentDefense?: Checked<OpponentDefense | null, DefenseRankReason> | null;
  // Lineup slot on a roster row; "unknown" or absent when the provider can't tell.
  slot?: RosterSlot;
};

/**
 * A player on a roster row. The API sends injury status checked: a known code (null: none
 * reported) or unknown with a reason. A plain code is "not checked here" and reads as known.
 */
export type RosterPlayer = Omit<Player, "injuryStatus"> & {
  injuryStatus?: InjuryInput;
};

export type Team = {
  teamId: string; // e.g., "r1"
  name: string; // e.g., "Team 1"
  owner: string; // e.g., "Alice"
  // True only when a configured identity matches this team. False is neutral, never "not yours".
  ownedByMe: boolean;
  // Overall standings as the provider reports them; absent or null when unreported.
  wins?: number | null;
  losses?: number | null;
  ties?: number | null;
  pointsFor?: number | null;
};

export type TeamWithPlayers = {
  team: Team;
  players: RosterPlayer[];
};

export type Roster = {
  leagueId: string;
  teams: TeamWithPlayers[];
};

// GET .../matchup?teamId=: the team's opponent for the provider's current matchup week. `opponent` is
// null when the provider has no pairing (no schedule yet, a bye); `week` is null when it names none.
// `scores` is null or absent where none are offered; a null side has no score to show yet.
export type MatchupScores = { yours: number | null; theirs: number | null };
export type Matchup = {
  scores?: MatchupScores | null;
  week: number | null;
  opponent: Team | null;
  starters: Player[];
};

// GET .../playoffs: the league's Playoff bracket. `bracket` is null before the playoffs start and
// for a provider that shows none.
export type Playoffs = { bracket: PlayoffBracket | null };
export type PlayoffBracket = {
  rounds: PlayoffRound[]; // earliest first
  placementGames: PlayoffGame[]; // between playoff teams only
};
export type PlayoffStatus = "upcoming" | "live" | "final";
export type PlayoffRound = {
  weeks: number[];
  status: PlayoffStatus;
  games: PlayoffGame[]; // top to bottom
};
export type PlayoffGame = {
  id: string;
  weeks: number[];
  status: PlayoffStatus;
  thisWeek: boolean; // in the provider's current week and not over
  place: number | null; // the place a placement game decides, when certain
  spots: PlayoffSpot[]; // one spot is a bye
  winnerTeamId: string | null; // only when the provider names one
  from: string[]; // the games of the round before that fill the spots, top to bottom
};
export type PlayoffSpot =
  | {
      kind: "team";
      teamId: string;
      name: string;
      seed: number | null;
      score: number | null;
    }
  | { kind: "awaited"; outcome: "winner" | "loser"; gameId: string }
  | { kind: "open" };

// One transaction of a league's Recent activity (GET .../activity), newest first. `at` is ISO 8601.
export type ActivityType =
  "waiverClaim" | "freeAgentAdd" | "drop" | "trade" | "commissioner";
export type ActivityMove = {
  kind: "add" | "drop";
  player: Player;
  teamId: string;
  teamName: string;
  fromTeamId?: string | null; // a trade's giving team
};
export type ActivityPick = {
  season: number;
  round: number;
  fromTeamId: string;
  toTeamId: string;
};
export type ActivityEntry = {
  id: string;
  at: string;
  type: ActivityType;
  status: "complete" | "pending";
  moves: ActivityMove[];
  bidAmount?: number | null;
  picks?: ActivityPick[] | null;
};

// The server's League availability verdict for one league (GLOSSARY.md). `reason` comes only with
// unknown; `waiverClearsAt` (UTC) only with onWaivers, and only when the clear time is known.
export type UnknownReason =
  | "unavailableLeague"
  | "incompleteRoster"
  | "waiverStatusUnavailable"
  | "unmatchedPlayer";

export type LeagueAvailability =
  | { state: "owned" }
  | { state: "freeAgent" }
  | { state: "onWaivers"; waiverClearsAt?: string }
  | { state: "unknown"; reason: UnknownReason }
  | { state: "noRosterSlot" };

export type PlayerOwnershipEntry = {
  provider: string;
  leagueId: string;
  leagueName?: string | null;
  // The team fields are set only when leagueAvailability is owned.
  teamId?: string | null;
  teamName?: string | null;
  ownerName?: string | null;
  // Where the player sits on the owning team; "unknown" or absent when the provider can't tell.
  slot?: RosterSlot;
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
  // Known week (null: no team) or unknown with a reason; absent or null when not checked here.
  byeWeek?: Checked<number | null, ByeReason> | null;
  age?: number | null;
  yearsExperience?: number | null;
};

// Whether a player is rostered across the configured leagues (GLOSSARY.md "Ownership headline").
// It never says whether the player can be added; each league's availableIn entry does.
export type OwnershipHeadline =
  | "unowned" // owned in 0 checked leagues
  | "ownedInSome" // owned in fewer than all
  | "owned" // owned in every configured league checked
  | "unknown"; // no league could be checked

export type LeagueRef = {
  provider: string;
  leagueId: string;
  leagueName: string;
};

export type OwnedLeagueRef = LeagueRef & {
  teamName: string | null;
  teamId: string | null; // matched against the league's Viewing-as team; null when unknown
};

// A league where the player can be got: a free agent, or on waivers until waiverClearsAt (UTC).
export type AvailableLeagueRef = LeagueRef &
  ({ state: "freeAgent" } | { state: "onWaivers"; waiverClearsAt?: string });

export type OwnershipSummary = {
  headline: OwnershipHeadline;
  ownedLeagues: number;
  checkedLeagues: number; // leagues with an answer; Unknown and No roster slot leagues excluded
  unavailableLeagues: number;
  ownedIn: OwnedLeagueRef[]; // leagues where rostered (with team)
  availableIn: AvailableLeagueRef[]; // leagues where a free agent or on waivers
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

// Whose Waiver ranking an answer is: one Expert panel's, never merged with another's.
export type ExpertPanel = "fantasyPros" | "fantasyFootballers";

// GET /api/waiver-ranks?panel=: this week's Waiver ranking per position, in the Expert panel's order.
export type WaiverRanks =
  | ReadyWaiverRanks
  | { panel: ExpertPanel; state: "notPublished"; week: number }
  // "unavailable": a read failed and there is no earlier good copy.
  | {
      panel: ExpertPanel;
      state: "notConfigured" | "offseason" | "unavailable";
    };

export type ReadyWaiverRanks = {
  panel: ExpertPanel;
  state: "ready";
  week: number;
  lastUpdatedUtc?: string; // oldest fetch of the ranks shown; absent with none
  isStale: boolean; // a later refresh failed
  positions: WaiverRanking[];
};

export type WaiverRanking =
  | ReadyWaiverRanking
  // "unavailable": the read failed and there is no earlier good copy.
  | { position: string; state: "notPublished" | "unavailable" };

export type ReadyWaiverRanking = {
  position: string;
  state: "ready";
  isStale: boolean; // a later refresh failed
  totalRanked: number; // how many the Expert panel ranked; `entries` can be fewer
  entries: WaiverRankEntry[];
};

// The canonical player, or what the Expert panel called an Unmatched player (GLOSSARY.md).
export type WaiverRankEntry = (
  | { player: PlayerDetail; unmatched?: never }
  | { unmatched: UnmatchedPlayer; player?: never }
) & {
  waiverRank: string; // the Expert panel's positional rank, e.g. "RB3"
  expertNote?: string;
  playerPageUrl?: string; // absent when the Expert panel has no page for the player
  faabRange?: FaabRange; // absent when the Expert panel gave none
  leagues: WaiverRankLeague[];
  ownershipHeadline: OwnershipHeadline;
};

// An Expert panel's suggested FAAB bid, in its own numbers (no unit is stated); 0–0 means bid nothing.
export type FaabRange = { low: number; high: number };

export type UnmatchedPlayer = Pick<
  PlayerDetail,
  "fullName" | "position" | "nflTeam"
>;

export type WaiverRankLeague = LeagueRef & {
  leagueAvailability: LeagueAvailability;
};
