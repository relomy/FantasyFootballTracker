import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { useOwnershipFor } from "@/queries/playerSearch";
import type { PlayerOwnership, TrendingPlayer } from "@/types/dtos";
import { StateChip } from "./StateChip";
import { TrendingList, type TrendingRow } from "./TrendingList";

const MAX_CHECKED = 10;

/** Chips for the leagues where the ownership endpoint says the player is on my roster. */
function mineChips(o: PlayerOwnership, meta: LeagueMetaMap) {
  return o.ownerships
    .filter((e) => e.teamId && e.ownedByMe)
    .map((e) => {
      const m = meta[leagueKey(e.provider, e.leagueId)];
      const state = { ...e, state: "mine" as const };
      return m ? (
        <StateChip key={e.provider + e.leagueId} meta={m} state={state} />
      ) : null;
    });
}

/**
 * Trending drops that `ownedByMe` places on one of my rosters. Trending only says a
 * player is rostered somewhere, so each rostered candidate's ownership is checked.
 */
export function BeingDropped({
  drops,
  meta,
}: {
  drops: TrendingPlayer[];
  meta: LeagueMetaMap;
}) {
  const candidates = drops
    .filter((d) => (d.ownership?.ownedIn.length ?? 0) > 0)
    .slice(0, MAX_CHECKED);
  const owns = useOwnershipFor(candidates.map((c) => c.player.playerId));
  const rows: TrendingRow[] = [];
  candidates.forEach((c, i) => {
    const data = owns[i]?.data;
    if (data?.ownerships.some((e) => e.ownedByMe))
      rows.push({
        player: c.player,
        delta: { count: c.activityCount, dir: "drop" },
        chips: mineChips(data, meta),
      });
  });
  const loading = owns.some((q) => q.isLoading);
  return (
    <TrendingList
      title="Being dropped"
      hint="On your roster, but the crowd is cutting them."
      rows={rows}
      empty={
        loading
          ? "Checking your rosters…"
          : "None of your players are being dropped widely."
      }
    />
  );
}
