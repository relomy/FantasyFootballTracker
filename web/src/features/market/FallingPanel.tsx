import { MarketList } from "./MarketList";
import { droppedOnRoster } from "@/lib/crossReference";
import type { MarketLens } from "./marketLens";
import { leagueKey } from "@/lib/leagueMeta";
import { TeamPicker } from "@/features/my-team/TeamPicker";
import { useViewingAs } from "@/hooks/useViewingAs";
import { useRostersQuery } from "@/queries/roster";
import type { ConfiguredLeague, TrendingPlayer } from "@/types/dtos";

/**
 * Falling players in one league: those on the explicitly chosen "Viewing as" team
 * first (nothing is chosen until the user picks, never the first team, #46), then
 * the full market-wide list.
 */
export function FallingPanel({
  league,
  drops,
  lens,
}: {
  league: ConfiguredLeague;
  drops: TrendingPlayer[];
  lens: MarketLens;
}) {
  const roster = useRostersQuery(league.provider, league.leagueId);
  const teams = roster.data?.teams ?? [];
  const teamList = teams.map((t) => t.team);
  const viewing = useViewingAs(league, teamList);
  const mine = teams.find((t) => t.team.teamId === viewing.teamId);
  // The pick made in this panel applies at once, before the page re-reads storage.
  const here: MarketLens = {
    ...lens,
    viewingAs: new Map(lens.viewingAs).set(
      leagueKey(league.provider, league.leagueId),
      viewing.teamId,
    ),
  };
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
          lens={here}
          empty="None of your players are trending down."
        />
      ) : (
        <p className="mt-4 rounded-lg border border-dashed border-border p-6 text-center text-sm text-muted-foreground">
          Pick your team in {league.name} to see which falling players you
          roster.
        </p>
      )}
      <MarketList
        title="Being dropped"
        hint="Trending drops across Sleeper."
        items={drops}
        kind="drop"
        lens={here}
        empty="No trending drops match."
      />
    </>
  );
}
