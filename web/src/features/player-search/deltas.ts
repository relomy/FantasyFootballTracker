import type { TrendingPlayers } from "@/types/dtos";
import type { Delta } from "./StateChip";

/** playerId -> trending add/drop count; an add wins if a player is somehow in both. */
export function buildDeltas(t: TrendingPlayers | undefined) {
  const out = new Map<string, Delta>();
  for (const i of t?.drops.items ?? [])
    out.set(i.player.playerId, { count: i.activityCount, dir: "drop" });
  for (const i of t?.adds.items ?? [])
    out.set(i.player.playerId, { count: i.activityCount, dir: "add" });
  return out;
}
