import { MarketList } from "./MarketList";
import { droppedOnRoster } from "@/lib/crossReference";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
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
  const viewing = useViewingAs(
    league,
    teams.map((t) => t.team),
  );
  const mine = teams.find((t) => t.team.teamId === viewing.teamId);
  const ids = new Set(mine?.players.map((p) => p.playerId));
  return (
    <>
      <label className="mt-5 flex items-center gap-2 text-sm">
        <span className="text-muted-foreground">Viewing as</span>
        <select
          value={viewing.teamId ?? ""}
          onChange={(e) =>
            e.target.value ? viewing.select(e.target.value) : viewing.clear()
          }
          className="rounded-md border border-input bg-card px-2 py-1.5 text-sm"
        >
          <option value="">Select a team</option>
          {teams.map(({ team }) => (
            <option key={team.teamId} value={team.teamId}>
              {team.name}
            </option>
          ))}
        </select>
      </label>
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
