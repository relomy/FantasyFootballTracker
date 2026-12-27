// The new injuries to show on Home. What was remembered when Home opened is compared against for
// as long as Home stays open; what is read now is remembered at once.
import { useEffect, useState } from "react";
import { injuryNews, type InjuryNews, type TeamRead } from "@/lib/injuryNews";
import { readSeenInjuries, writeSeenInjuries } from "@/lib/seenInjuries";
import type { MyTeams } from "@/features/standing/useMyTeams";

// The leagues with a picked team, and those that couldn't be read.
const teamReads = ({ leagues }: MyTeams): TeamRead[] =>
  leagues.flatMap(({ key, team }): TeamRead[] => {
    if (team.state === "picked") return [{ key, team }];
    return team.state === "failed" ? [{ key, team: null }] : [];
  });

/** Null while the teams are being read. */
export function useInjuryNews(mine: MyTeams): InjuryNews | null {
  const [before] = useState(readSeenInjuries);
  const news = mine.pending ? null : injuryNews(before, teamReads(mine));
  useEffect(() => {
    if (news) writeSeenInjuries(news.next);
  });
  return news;
}
