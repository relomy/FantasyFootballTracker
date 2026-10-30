import { MarketList } from "./MarketList";
import { droppedOnRoster } from "@/lib/crossReference";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import { mineTeamIds } from "@/lib/ownershipStates";
import { TeamPicker } from "@/features/my-team/TeamPicker";
import { useViewingAs } from "@/hooks/useViewingAs";
import { useRostersQuery } from "@/queries/roster";
import type { ConfiguredLeague, TrendingPlayer } from "@/types/dtos";

/**
 * Falling players on the roster of the explicitly chosen "Viewing as" team in one
 * league. Nothing is chosen until the user picks (never the first team, #46).
 */
export function FallingPanel({
  league,
  drops,
  meta,
}: {
  league: ConfiguredLeague;
  drops: TrendingPlayer[];
  meta: LeagueMetaMap;
}) {
  const roster = useRostersQuery(league.provider, league.leagueId);
  const teams = roster.data?.teams ?? [];
  const teamList = teams.map((t) => t.team);
  const viewing = useViewingAs(league, teamList, mineTeamIds(teamList));
  const mine = teams.find((t) => t.team.teamId === viewing.teamId);
  const ids = new Set(mine?.players.map((p) => p.playerId));
  return (
    <>
      <div className="mt-5 flex">
        <TeamPicker
          teams={teamList}
          value={viewing.teamId}
          onChange={viewing.select}
        />
      </div>
      {mine ? (
        <MarketList
          title="On your roster"
          hint={`Trending drops on ${mine.team.name} in ${league.name}.`}
          items={droppedOnRoster(drops, ids)}
          kind="drop"
          meta={meta}
          empty="None of your players are trending down."
        />
      ) : (
        <p className="mt-4 rounded-lg border border-dashed border-border p-6 text-center text-sm text-muted-foreground">
          Pick your team in {league.name} to see which falling players you
          roster.
        </p>
      )}
    </>
  );
}
