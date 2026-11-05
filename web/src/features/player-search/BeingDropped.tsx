import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { isMine } from "@/lib/ownershipStates";
import { readViewingAs } from "@/lib/viewingAs";
import { useOwnershipFor } from "@/queries/playerSearch";
import type {
  ConfiguredLeague,
  PlayerOwnership,
  PlayerOwnershipEntry,
  TrendingPlayer,
} from "@/types/dtos";
import { StateChip } from "./StateChip";
import { TrendingList, type TrendingRow } from "./TrendingList";

const MAX_CHECKED = 10;

type MineTest = (e: PlayerOwnershipEntry) => boolean;

/**
 * Mine in a league = the team picked under Viewing as (shared with My team and
 * Market). With nothing picked, only the endpoint's own ownedByMe flag counts; no
 * team is ever guessed (#46).
 */
function mineTest(leagues: ConfiguredLeague[]): MineTest {
  const picked = new Map(
    leagues.map((l) => [leagueKey(l.provider, l.leagueId), readViewingAs(l)]),
  );
  return (e) => {
    const sel = picked.get(leagueKey(e.provider, e.leagueId));
    return sel ? e.teamId === sel : isMine(e);
  };
}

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
  picked: boolean;
};

/** Honest empty copy: an empty result is only "none" when we could actually tell. */
function emptyCopy({ loading, failed, checked, picked }: Checks): string {
  if (loading) return "Checking your rosters…";
  if (failed)
    return "Could not check your rosters, so we can't tell which dropped players are yours.";
  if (checked === 0) return "No rostered players are being dropped right now.";
  if (picked) return "None of your players are being dropped.";
  return "None of these matched your rosters. If you haven't picked a team under Viewing as (and no team identity is configured), we can't tell which players are yours.";
}

/**
 * Trending drops that `ownedByMe` places on one of my rosters. Trending only says a
 * player is rostered somewhere, so each rostered candidate's ownership is checked.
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
  const mine = mineTest(leagues);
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
    loading: owns.some((q) => q.isLoading),
    failed: owns.some((q) => q.isError),
    checked: candidates.length,
    picked: leagues.some((l) => readViewingAs(l) !== null),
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
