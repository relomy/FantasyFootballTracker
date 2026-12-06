import { useEffect, useSyncExternalStore } from "react";
import {
  addRecent,
  clearRecents,
  recentsSnapshot,
  subscribeRecents,
} from "@/lib/recents";
import { useGetPlayer } from "@/queries/playerSearch";
import type { Player } from "@/types/dtos";

/**
 * Recently opened players. A player counts as opened when picked from a list or
 * when its detail loads for the open `playerId` (so deep links record too).
 */
export function useRecents(openId: string | null) {
  const recents = useSyncExternalStore(subscribeRecents, recentsSnapshot);
  const opened = useGetPlayer(openId ?? "", openId !== null).data;
  // Writes to the store only; the subscription above re-renders with the new list.
  useEffect(() => {
    if (opened) addRecent(opened);
  }, [opened]);
  return {
    recents,
    open: (p: Player) => addRecent(p),
    clear: clearRecents,
  };
}
