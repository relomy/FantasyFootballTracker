// The new injuries to show on Home. What was remembered when Home opened is compared against for
// as long as Home stays open; what is read now is remembered at once.
import { useEffect, useState } from "react";
import { injuryNews, type InjuryNews } from "@/lib/injuryNews";
import { readSeenInjuries, writeSeenInjuries } from "@/lib/seenInjuries";
import type { MyTeams } from "./useMyTeams";

/** Null while the teams are being read. */
export function useInjuryNews({ pending, teams }: MyTeams): InjuryNews | null {
  const [before] = useState(readSeenInjuries);
  const news = pending ? null : injuryNews(before, teams);
  useEffect(() => {
    if (news) writeSeenInjuries(news.next);
  });
  return news;
}
