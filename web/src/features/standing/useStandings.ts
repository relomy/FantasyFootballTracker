// Where a player stands in a league: the one rule for "mine", for when that is still being
// checked, and for when it couldn't be.
import { leagueKey } from "@/lib/leagueMeta";
import {
  leagueState,
  verdictState,
  type LeagueState,
} from "@/lib/ownershipStates";
import { useOwnershipFor } from "@/queries/playerSearch";
import type { ConfiguredLeague, WaiverRankEntry } from "@/types/dtos";
import { useViewingAsTeams } from "./useViewingAsTeams";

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
  const { teams, rosters } = useViewingAsTeams(leagues);
  const reads = new Map(leagues.map((l, i) => [keyOf(l), rosters[i]]));

  function onMyTeam(league: ConfiguredLeague, playerId: string): boolean {
    const teamId = teams.get(keyOf(league));
    return !!reads
      .get(keyOf(league))
      ?.data?.teams.find((t) => t.team.teamId === teamId)
      ?.players.some((p) => p.playerId === playerId);
  }

  function settle(
    league: ConfiguredLeague,
    state: LeagueState,
    mine: boolean,
  ): Standing {
    if (state.state !== "owned" && state.state !== "mine")
      return { state, mineUnchecked: false };
    const read = reads.get(keyOf(league));
    if (read?.isPending) return CHECKING;
    if (mine || state.state === "mine")
      return { state: { ...state, state: "mine" }, mineUnchecked: false };
    return { state, mineUnchecked: !!read?.isError && !read.data };
  }

  return { teams, onMyTeam, settle };
}

/** Standings read from each listed player's ownership. */
export function useOwnershipStandings(
  leagues: ConfiguredLeague[],
  playerIds: string[],
): StandingOf<string> {
  const reads = useOwnershipFor(playerIds);
  const { teams, settle } = useMine(leagues);
  return (playerId, league) => {
    const own = reads[playerIds.indexOf(playerId)];
    if (!own || own.isPending) return CHECKING;
    // An owned verdict names its team, so the roster only settles whether that team is mine.
    return settle(league, leagueState(league, own.data, teams), false);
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
