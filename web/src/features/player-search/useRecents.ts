import { useEffect, useState } from "react";
import { addRecent, clearRecents, readRecents } from "@/lib/recents";
import { useGetPlayer } from "@/queries/playerSearch";
import type { Player } from "@/types/dtos";

/**
 * Recently opened players. A player counts as opened when picked from a list or
 * when its detail loads for the open `playerId` (so deep links record too).
 */
export function useRecents(openId: string | null) {
  const [recents, setRecents] = useState(readRecents);
  const opened = useGetPlayer(openId ?? "", openId !== null).data;
  useEffect(() => {
    if (opened) setRecents(addRecent(opened));
  }, [opened]);
  return {
    recents,
    open: (p: Player) => setRecents(addRecent(p)),
    clear: () => setRecents(clearRecents()),
  };
}
