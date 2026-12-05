import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { ownedByViewingAsTeam } from "@/lib/ownershipStates";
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

/** A candidate whose ownership check came back. */
type CheckedCandidate = { candidate: TrendingPlayer; data: PlayerOwnership };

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
  const owns = useOwnershipFor(
    candidates.map((candidate) => candidate.player.playerId),
  );
  const mine: MineTest = (e) => ownedByViewingAsTeam(e, teams);
  // `owns[i]` belongs to `candidates[i]`: useQueries returns results in query order.
  const rows: TrendingRow[] = candidates
    .map((candidate, i) => ({ candidate, data: owns[i]?.data }))
    .filter(
      (checked): checked is CheckedCandidate =>
        checked.data?.ownerships.some(mine) === true,
    )
    .map(({ candidate, data }) => ({
      player: candidate.player,
      delta: { count: candidate.activityCount, dir: "drop" },
      chips: mineChips(data, meta, mine),
    }));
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
