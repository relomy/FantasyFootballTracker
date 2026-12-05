import { viewingAsTeam } from "@/hooks/useViewingAs";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { useOwnershipFor } from "@/queries/playerSearch";
import { useRostersFor } from "@/queries/roster";
import type {
  ConfiguredLeague,
  PlayerOwnership,
  PlayerOwnershipEntry,
  Roster,
  TrendingPlayer,
} from "@/types/dtos";
import { StateChip } from "./StateChip";
import { TrendingList, type TrendingRow } from "./TrendingList";

const MAX_CHECKED = 10;

type MineTest = (e: PlayerOwnershipEntry) => boolean;

/**
 * Viewing-as team per league, resolved from each league's roster by the same rule as
 * My team and Market. A league whose roster has not loaded resolves no team.
 * `rosters[i]` belongs to `leagues[i]`: useQueries returns results in query order.
 */
function viewingAsTeams(
  leagues: ConfiguredLeague[],
  rosters: { data?: Roster }[],
): Map<string, string | null> {
  return new Map(
    leagues.map((l, i) => [
      leagueKey(l.provider, l.leagueId),
      viewingAsTeam(l, rosters[i]?.data?.teams.map((t) => t.team) ?? []),
    ]),
  );
}

/** Mine = the entry's team is the league's Viewing-as team; no team is ever guessed (#46). */
const mineTest =
  (teams: Map<string, string | null>): MineTest =>
  (e) =>
    !!e.teamId && teams.get(leagueKey(e.provider, e.leagueId)) === e.teamId;

/** Chips for the leagues where the player is on my roster. */
function mineChips(o: PlayerOwnership, meta: LeagueMetaMap, mine: MineTest) {
  return o.ownerships
    .filter((e) => e.teamId && mine(e))
    .map((e) => {
      const m = meta[leagueKey(e.provider, e.leagueId)];
      const state = { ...e, state: "mine" as const };
      return m ? (
        <StateChip key={e.provider + e.leagueId} meta={m} state={state} />
      ) : null;
    });
}

type Checks = {
  loading: boolean;
  failed: boolean;
  checked: number;
  hasViewingAsTeam: boolean;
};

/** Honest empty copy: an empty result is only "none" when we could actually tell. */
function emptyCopy({
  loading,
  failed,
  checked,
  hasViewingAsTeam,
}: Checks): string {
  if (checked === 0) return "No rostered players are being dropped right now.";
  if (loading) return "Checking your rosters…";
  if (failed)
    return "Could not check your rosters, so we can't tell which dropped players are yours.";
  if (hasViewingAsTeam) return "None of your players are being dropped.";
  return "None of these matched your rosters. If you haven't picked a team under Viewing as (and no team identity is configured), we can't tell which players are yours.";
}

/**
 * Trending drops on my Viewing-as team in any league. Trending only says a player
 * is rostered somewhere, so each rostered candidate's ownership is checked.
 */
export function BeingDropped({
  drops,
  meta,
  leagues,
}: {
  drops: TrendingPlayer[];
  meta: LeagueMetaMap;
  leagues: ConfiguredLeague[];
}) {
  const rosters = useRostersFor(leagues);
  const teams = viewingAsTeams(leagues, rosters);
  const mine = mineTest(teams);
  const candidates = drops
    .filter((d) => (d.ownership?.ownedIn.length ?? 0) > 0)
    .slice(0, MAX_CHECKED);
  const owns = useOwnershipFor(candidates.map((c) => c.player.playerId));
  const rows: TrendingRow[] = [];
  candidates.forEach((c, i) => {
    const data = owns[i]?.data;
    if (data?.ownerships.some((e) => e.teamId && mine(e)))
      rows.push({
        player: c.player,
        delta: { count: c.activityCount, dir: "drop" },
        chips: mineChips(data, meta, mine),
      });
  });
  const checks = {
    loading: [...owns, ...rosters].some((q) => q.isLoading),
    failed: [...owns, ...rosters].some((q) => q.isError),
    checked: candidates.length,
    hasViewingAsTeam: [...teams.values()].some((id) => id !== null),
  };
  return (
    <TrendingList
      title="Being dropped"
      hint={`On your roster, but the crowd is cutting them. Checks the top ${MAX_CHECKED} most-dropped players rostered in your leagues.`}
      rows={rows}
      empty={emptyCopy(checks)}
    />
  );
}
