// GET /api/players/{id}/ownership, and the ownership summary trending items carry. Derived from
// the rosters so a player's league states never contradict them: rostered is owned; otherwise
// the verdict below, else free agent.
import type {
  AvailableLeagueRef,
  LeagueAvailability,
  OwnershipSummary,
  PlayerOwnership,
  PlayerOwnershipEntry,
  TeamWithPlayers,
} from "@/types/dtos";
import { configuredLeagues, type MockLeagueId } from "./leagues.ts";
import { MOCK_NOW, playerById } from "./players.ts";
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

const leagueRefOf = (e: PlayerOwnershipEntry) => ({
  provider: e.provider,
  leagueId: e.leagueId,
  leagueName: e.leagueName ?? e.leagueId,
});

const ownedLeagueRefOf = (e: PlayerOwnershipEntry) => ({
  ...leagueRefOf(e),
  teamName: e.teamName ?? null,
  teamId: e.teamId ?? null,
});

const ownedEverywhere = (owned: number, checked: number, unavailable: number) =>
  owned === checked && unavailable === 0;

function headline(
  owned: number,
  checked: number,
  unavailable: number,
): OwnershipSummary["headline"] {
  if (checked === 0) return "unknown";
  if (owned === 0) return "unowned";
  return ownedEverywhere(owned, checked, unavailable) ? "owned" : "ownedInSome";
}

/** The trending ownership summary for a player, built from the same entries (GLOSSARY.md). */
export function summaryFor(playerId: string): OwnershipSummary {
  const entries = ownershipFor(playerId)?.ownerships ?? [];
  const ownedIn = entries.flatMap((e) =>
    e.leagueAvailability.state === "owned" ? [ownedLeagueRefOf(e)] : [],
  );
  const availableIn = entries.flatMap((e): AvailableLeagueRef[] => {
    const v = e.leagueAvailability;
    if (v.state === "freeAgent") return [{ ...leagueRefOf(e), state: v.state }];
    if (v.state === "onWaivers") return [{ ...leagueRefOf(e), ...v }];
    return [];
  });
  const unavailableLeagues = entries.filter(
    (e) => e.leagueAvailability.state === "unknown",
  ).length;
  const checkedLeagues = ownedIn.length + availableIn.length;
  return {
    headline: headline(ownedIn.length, checkedLeagues, unavailableLeagues),
    ownedLeagues: ownedIn.length,
    checkedLeagues,
    unavailableLeagues,
    ownedIn,
    availableIn,
    asOfUtc: MOCK_NOW,
  };
}
