import { StaleMark } from "./StaleMark";
import type { LeagueDropHint } from "./useDropHint";

/** Follows a drop hint's text when only stale ranks still rank the player. */
export function StaleStillRanked({ hint }: { hint: LeagueDropHint | null }) {
  if (hint?.state !== "candidate" || hint.stillRanked !== "stale") return null;
  return (
    <>
      {" "}
      <StaleMark>Still ranked</StaleMark>.
    </>
  );
}
