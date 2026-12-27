// Your team in each configured league, or why there isn't one to look at.
import { useViewingAsTeams } from "@/features/standing/useViewingAsTeams";
import { labelLeagues, type LabelledLeague } from "@/lib/leagueMeta";
import type { ConfiguredLeague, RosterPlayer } from "@/types/dtos";

export type MyTeam = LabelledLeague & {
  /** Null when the league's rosters couldn't be read. */
  team: { teamId: string; players: RosterPlayer[] } | null;
};

export type MyTeams = {
  /** A roster is still being read, so nothing below is complete. */
  pending: boolean;
  /** Leagues with a picked team, and those that couldn't be read, in configured order. */
  teams: MyTeam[];
  /** Leagues read where no team is picked. */
  noTeam: LabelledLeague[];
};

export function useMyTeams(leagues: ConfiguredLeague[]): MyTeams {
  const { teams: picked, rosters } = useViewingAsTeams(leagues);
  const mine: MyTeams = { pending: false, teams: [], noTeam: [] };
  labelLeagues(leagues).forEach((league, i) => {
    const read = rosters[i];
    if (!read?.data) {
      if (read?.isError) mine.teams.push({ ...league, team: null });
      else mine.pending = true;
      return;
    }
    const teamId = picked.get(league.key);
    const team = read.data.teams.find((t) => t.team.teamId === teamId);
    if (team)
      mine.teams.push({
        ...league,
        team: { teamId: team.team.teamId, players: team.players },
      });
    else mine.noTeam.push(league);
  });
  return mine;
}
