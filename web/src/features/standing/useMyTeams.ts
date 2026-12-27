// Your team in each configured league, or why there isn't one to look at. The one place a league's
// rosters and your Viewing-as pick are put together.
import { viewingAsTeam } from "@/hooks/useViewingAs";
import { labelLeagues, leagueKey, type LabelledLeague } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";
import { useRostersFor } from "@/queries/roster";
import type { ConfiguredLeague, RosterPlayer } from "@/types/dtos";

export type TeamInLeague =
  | { state: "loading" }
  /** The league's rosters couldn't be read. */
  | { state: "failed" }
  /** Read, and no team is picked. */
  | { state: "none" }
  | { state: "picked"; teamId: string; players: RosterPlayer[] };

export type LeagueTeam = LabelledLeague & { team: TeamInLeague };

export type MyTeams = {
  /** Every league asked about, in order. */
  leagues: LeagueTeam[];
  /** A roster is still being read, so nothing below is complete. */
  pending: boolean;
  /** Leagues that couldn't be read. */
  failed: LabelledLeague[];
  /** Leagues read where no team is picked. */
  noTeam: LabelledLeague[];
  /** Every league was read and none has a team picked. */
  nonePicked: boolean;
  /** The picked team id per league key, for telling an owned player apart as yours. */
  teamIds: ViewingAsTeams;
  of: (league: ConfiguredLeague) => TeamInLeague;
};

type Read = ReturnType<typeof useRostersFor>[number] | undefined;

function teamIn(league: ConfiguredLeague, read: Read): TeamInLeague {
  if (!read?.data) return { state: read?.isError ? "failed" : "loading" };
  const teamId = viewingAsTeam(
    league,
    read.data.teams.map((t) => t.team),
  );
  const found = read.data.teams.find((t) => t.team.teamId === teamId);
  return found
    ? { state: "picked", teamId: found.team.teamId, players: found.players }
    : { state: "none" };
}

export function useMyTeams(configured: ConfiguredLeague[]): MyTeams {
  const reads = useRostersFor(configured);
  // The labelled leagues are made fresh here, so each can be given its team.
  const leagues = labelLeagues(configured).map((l, i) =>
    Object.assign(l, { team: teamIn(l.league, reads[i]) }),
  );
  const inState = (state: TeamInLeague["state"]) =>
    leagues.filter((l) => l.team.state === state);
  const noTeam = inState("none");
  const byKey = new Map(leagues.map((l) => [l.key, l.team]));
  return {
    leagues,
    pending: inState("loading").length > 0,
    failed: inState("failed"),
    noTeam,
    nonePicked: leagues.length > 0 && noTeam.length === leagues.length,
    teamIds: new Map(
      leagues.map((l) => [
        l.key,
        l.team.state === "picked" ? l.team.teamId : null,
      ]),
    ),
    of: (league) =>
      byKey.get(leagueKey(league.provider, league.leagueId)) ?? {
        state: "loading",
      },
  };
}
