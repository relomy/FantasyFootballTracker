// Where a player stands in a league: the one rule for "mine", for when that is still being
// checked, and for when it couldn't be.
import { leagueKey } from "@/lib/leagueMeta";
import {
  availableState,
  leagueState,
  ownedRefIsMine,
  verdictState,
  type LeagueState,
} from "@/lib/ownershipStates";
import { useOwnershipFor } from "@/queries/playerSearch";
import type {
  ConfiguredLeague,
  TrendingPlayer,
  WaiverRankEntry,
} from "@/types/dtos";
import { useMyTeams } from "./useMyTeams";

export type Standing = {
  /** Null while being checked. */
  state: LeagueState | null;
  /** Taken, but the roster that says whether the player is yours could not be read. */
  mineUnchecked: boolean;
};

export type StandingOf<P> = (player: P, league: ConfiguredLeague) => Standing;

const CHECKING: Standing = { state: null, mineUnchecked: false };

const keyOf = (l: ConfiguredLeague) => leagueKey(l.provider, l.leagueId);

// A taken player waits for that league's roster, so they never read "Taken" and then turn out
// to be yours.
function useMine(leagues: ConfiguredLeague[]) {
  const mine = useMyTeams(leagues);

  function onMyTeam(league: ConfiguredLeague, playerId: string): boolean {
    const team = mine.of(league);
    return (
      team.state === "picked" &&
      team.players.some((p) => p.playerId === playerId)
    );
  }

  function settle(
    league: ConfiguredLeague,
    state: LeagueState,
    isMine: boolean,
  ): Standing {
    if (state.state !== "owned" && state.state !== "mine")
      return { state, mineUnchecked: false };
    const read = mine.of(league).state;
    if (read === "loading") return CHECKING;
    if (isMine || state.state === "mine")
      return { state: { ...state, state: "mine" }, mineUnchecked: false };
    return { state, mineUnchecked: read === "failed" };
  }

  return { teams: mine.teamIds, onMyTeam, settle };
}

/** Standings read from each listed player's ownership. */
export function useOwnershipStandings(
  leagues: ConfiguredLeague[],
  playerIds: string[],
) {
  const reads = useOwnershipFor(playerIds);
  const { teams, settle } = useMine(leagues);
  const standingOf: StandingOf<string> = (playerId, league) => {
    const own = reads[playerIds.indexOf(playerId)];
    if (!own || own.isPending) return CHECKING;
    // An owned verdict names its team, so the roster only settles whether that team is mine.
    return settle(league, leagueState(league, own.data, teams), false);
  };
  return {
    standingOf,
    /** Reads one player's ownership again. */
    retry: (playerId: string) =>
      void reads[playerIds.indexOf(playerId)]?.refetch(),
  };
}

/** Standings read from Waiver ranks verdicts, which name no owning team. */
export function useVerdictStandings(
  leagues: ConfiguredLeague[],
): StandingOf<WaiverRankEntry> {
  const { onMyTeam, settle } = useMine(leagues);
  return ({ player, leagues: sent }, league) => {
    const verdict = sent.find(
      (l) => leagueKey(l.provider, l.leagueId) === keyOf(league),
    );
    const state = verdictState(league, verdict?.leagueAvailability);
    if (!player) return { state, mineUnchecked: false };
    return settle(league, state, onMyTeam(league, player.playerId));
  };
}

// A league the summary doesn't list is one it only counted.
function unlisted(
  league: ConfiguredLeague,
  ownership: TrendingPlayer["ownership"],
): Standing {
  const state =
    ownership?.unavailableLeagues === 0 ? "noRosterSlot" : "unknown";
  const { provider, leagueId } = league;
  return { state: { provider, leagueId, state }, mineUnchecked: false };
}

/**
 * Standings read from the ownership summary a trending item carries, so nothing is read per
 * player. The summary lists where the player is rostered or available and only counts the other
 * leagues: those read "No roster slot" when none was unavailable, and "Unknown" otherwise.
 */
export function useTrendingStandings(
  leagues: ConfiguredLeague[],
): StandingOf<TrendingPlayer> {
  const { teams, settle } = useMine(leagues);
  return ({ ownership }, league) => {
    const here = (ref: { provider: string; leagueId: string }) =>
      leagueKey(ref.provider, ref.leagueId) === keyOf(league);
    const open = ownership?.availableIn.find(here);
    if (open) return { state: availableState(open), mineUnchecked: false };
    const owned = ownership?.ownedIn.find(here);
    if (!owned) return unlisted(league, ownership);
    const { provider, leagueId } = league;
    const team = owned.teamName ?? undefined;
    const state = { provider, leagueId, state: "owned" as const, team };
    const settled = settle(league, state, ownedRefIsMine(owned, teams));
    const noTeam = owned.teamId === null && settled.state?.state === "owned";
    return noTeam ? { ...settled, mineUnchecked: true } : settled;
  };
}
