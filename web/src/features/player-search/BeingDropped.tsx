import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import {
  ownedByViewingAsTeam,
  type ViewingAsTeams,
} from "@/lib/ownershipStates";
import { useOwnershipFor } from "@/queries/playerSearch";
import type {
  ConfiguredLeague,
  PlayerOwnership,
  PlayerOwnershipEntry,
  TrendingPlayer,
} from "@/types/dtos";
import { StateChip } from "./StateChip";
import { TrendingList, type TrendingRow } from "./TrendingList";
import { useViewingAsTeams } from "./useViewingAsTeams";

const MAX_CHECKED = 10;

type MineTest = (e: PlayerOwnershipEntry) => boolean;

const mineTest =
  (teams: ViewingAsTeams): MineTest =>
  (e) =>
    ownedByViewingAsTeam(e, teams);

/** Chips for the leagues where the player is on my roster. */
function mineChips(o: PlayerOwnership, meta: LeagueMetaMap, mine: MineTest) {
  return o.ownerships.filter(mine).map((e) => {
    const m = meta[leagueKey(e.provider, e.leagueId)];
    const state = { ...e, state: "mine" as const };
    return m ? (
      <StateChip key={e.provider + e.leagueId} meta={m} state={state} />
    ) : null;
  });
}

/** Trending says the player is rostered in at least one league. */
function rosteredSomewhere(d: TrendingPlayer): boolean {
  return (d.ownership?.ownedIn.length ?? 0) > 0;
}

/** One row per candidate on my Viewing-as team; `owns[i]` belongs to `candidates[i]`. */
function rowsOnMyTeam(
  candidates: TrendingPlayer[],
  owns: { data?: PlayerOwnership }[],
  meta: LeagueMetaMap,
  mine: MineTest,
): TrendingRow[] {
  const rows: TrendingRow[] = [];
  for (const [i, c] of candidates.entries()) {
    const data = owns[i]?.data;
    if (data?.ownerships.some(mine))
      rows.push({
        player: c.player,
        delta: { count: c.activityCount, dir: "drop" },
        chips: mineChips(data, meta, mine),
      });
  }
  return rows;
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
  const { teams, rosters } = useViewingAsTeams(leagues);
  const candidates = drops.filter(rosteredSomewhere).slice(0, MAX_CHECKED);
  const owns = useOwnershipFor(candidates.map((c) => c.player.playerId));
  const rows = rowsOnMyTeam(candidates, owns, meta, mineTest(teams));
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
