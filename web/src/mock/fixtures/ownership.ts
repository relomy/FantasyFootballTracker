// GET /api/players/{id}/ownership, and the ownership trending items carry. Derived from
// the rosters so a player's league states never contradict them: rostered is owned; otherwise
// the verdict below, else free agent.
import type {
  LeagueAvailability,
  PlayerOwnership,
  PlayerOwnershipEntry,
  TeamWithPlayers,
  TrendingLeague,
  WaiverRankLeague,
} from "@/types/dtos";
import { configuredLeagues, type MockLeagueId } from "./leagues.ts";
import { playerById } from "./players.ts";
import { isMineTeam, rosters } from "./rosters.ts";

/** The next day's 08:00 UTC: "W · Thu" against MOCK_NOW. */
export const WAIVERS_CLEAR_AT = "2026-11-05T08:00:00Z";

type NotOwned = Exclude<LeagueAvailability, { state: "owned" }>;

/** Verdicts other than free agent for players nobody rosters in that league. */
const verdicts: Partial<
  Record<string, Partial<Record<MockLeagueId, NotOwned>>>
> = {
  "m-301": {
    "mock-sl-1": { state: "onWaivers", waiverClearsAt: WAIVERS_CLEAR_AT },
  },
  "m-203": {
    "mock-sl-2": { state: "onWaivers", waiverClearsAt: WAIVERS_CLEAR_AT },
    "mock-espn-1": { state: "onWaivers" },
  },
  "m-202": {
    "mock-sl-2": { state: "unknown", reason: "incompleteRoster" },
    "mock-espn-1": { state: "noRosterSlot" },
  },
};

const slotIn = (team: TeamWithPlayers, playerId: string) =>
  team.players.find((x) => x.playerId === playerId)?.slot;

function entryFor(
  playerId: string,
  league: (typeof configuredLeagues)[number],
): PlayerOwnershipEntry {
  const base = {
    provider: league.provider,
    leagueId: league.leagueId,
    leagueName: league.name,
  };
  const owner = rosters[league.leagueId].find((t) =>
    t.players.some((x) => x.playerId === playerId),
  );
  if (owner)
    return {
      ...base,
      teamId: owner.team.teamId,
      teamName: owner.team.name,
      ownerName: owner.team.owner,
      slot: slotIn(owner, playerId),
      ownedByMe: isMineTeam(owner.team.teamId),
      leagueAvailability: { state: "owned" },
    };
  return {
    ...base,
    ownedByMe: false,
    leagueAvailability: verdicts[playerId]?.[league.leagueId] ?? {
      state: "freeAgent",
    },
  };
}

/** A known player's ownership across the configured leagues; null for an unknown id. */
export function ownershipFor(playerId: string): PlayerOwnership | null {
  const player = playerById(playerId);
  if (!player) return null;
  return {
    playerId,
    fullName: player.fullName,
    ownerships: configuredLeagues.map((l) => entryFor(playerId, l)),
  };
}

const verdictOf = (e: PlayerOwnershipEntry): WaiverRankLeague => ({
  provider: e.provider,
  leagueId: e.leagueId,
  leagueName: e.leagueName ?? e.leagueId,
  leagueAvailability: e.leagueAvailability,
});

/** A player's League availability in each configured league, as Waiver ranks sends it. */
export const verdictsFor = (playerId: string): WaiverRankLeague[] =>
  (ownershipFor(playerId)?.ownerships ?? []).map(verdictOf);

const orAbsent = (value: string | null | undefined) => value ?? undefined;

// The team fields are on an entry only when it is owned.
const trendingLeagueOf = (e: PlayerOwnershipEntry): TrendingLeague =>
  Object.assign(verdictOf(e), {
    teamId: orAbsent(e.teamId),
    teamName: orAbsent(e.teamName),
  });

/** The same for a trending item, which also names the owning team. */
export const trendingOwnershipFor = (playerId: string): TrendingLeague[] =>
  (ownershipFor(playerId)?.ownerships ?? []).map(trendingLeagueOf);
