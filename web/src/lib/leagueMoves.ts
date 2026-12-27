// The one sentence above a league's moves: who made the most of them.
import { activitySides } from "@/lib/activity";
import type { Said } from "@/lib/standings";
import type { ActivityEntry } from "@/types/dtos";

const period = (weeks: number): string => {
  if (weeks === 1) return "week";
  return weeks === 2 ? "two weeks" : `${weeks} weeks`;
};

/** The team in more entries than any other. A commissioner move is nobody's. */
function busiest(
  entries: ActivityEntry[],
  teamNames: Record<string, string>,
): { name: string; count: number } | null {
  const teams = new Map<string, { name: string; count: number }>();
  for (const e of entries.filter((x) => x.type !== "commissioner")) {
    for (const { teamId, teamName } of activitySides(e, teamNames)) {
      const count = (teams.get(teamId)?.count ?? 0) + 1;
      teams.set(teamId, { name: teamName, count });
    }
  }
  const [first, second] = [...teams.values()].toSorted(
    (a, b) => b.count - a.count,
  );
  return first && first.count > (second?.count ?? 0) ? first : null;
}

/** `weeks` is how far back the entries were asked for. */
export function movesSummary(
  entries: ActivityEntry[],
  weeks: number,
  teamNames: Record<string, string> = {},
): Said {
  const total = entries.length;
  const span = `in the last ${period(weeks)}.`;
  if (total === 0) return { name: null, text: `No moves ${span}` };
  const top = total > 1 ? busiest(entries, teamNames) : null;
  if (top)
    return {
      name: top.name,
      text: ` made ${top.count} of the ${total} moves ${span}`,
    };
  return {
    name: null,
    text: `${total} ${total === 1 ? "move" : "moves"} ${span}`,
  };
}
