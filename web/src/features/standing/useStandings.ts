// Where a player stands in a league: the one rule for "mine", for when that is still being
// checked, and for when it couldn't be.
import { leagueKey } from "@/lib/leagueMeta";
import {
  isViewingAsTeam,
  leagueState,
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

const keyOf = (l: { provider: string; leagueId: string }) =>
  leagueKey(l.provider, l.leagueId);

// The league's own entry among those sent with a player.
const entryFor = <E extends { provider: string; leagueId: string }>(
  sent: E[] | undefined,
  league: ConfiguredLeague,
) => sent?.find((e) => keyOf(e) === keyOf(league));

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
    const verdict = entryFor(sent, league);
    const state = verdictState(league, verdict?.leagueAvailability);
    if (!player) return { state, mineUnchecked: false };
    return settle(league, state, onMyTeam(league, player.playerId));
  };
}

/** Standings read from the entries a trending item carries, so nothing is read per player. */
export function useTrendingStandings(
  leagues: ConfiguredLeague[],
): StandingOf<TrendingPlayer> {
  const { teams, settle } = useMine(leagues);
  return ({ ownership }, league) => {
    // A deploy serves the new web before it restarts the API, which may send another shape.
    const entries = Array.isArray(ownership) ? ownership : undefined;
    const sent = entryFor(entries, league);
    const state = {
      ...verdictState(league, sent?.leagueAvailability),
      team: sent?.teamName,
      // A trending row says no more than "Couldn't check".
      reason: undefined,
    };
    const isMine = isViewingAsTeam(league, sent?.teamId, teams);
    return settle(league, state, isMine);
  };
}
