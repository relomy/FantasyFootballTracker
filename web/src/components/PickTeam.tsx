import { CouldntCheck } from "@/components/CouldntCheck";
import { cn } from "@/lib/utils";
import { Fragment } from "react";
import { Link } from "react-router-dom";
import type { LabelledLeague } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";

/** Leagues with no Viewing-as team, named with links to pick one. Nothing when there are none. */
export function PickTeam({
  leagues,
  to,
  className,
}: {
  leagues: LabelledLeague[];
  /** What picking a team gets you: "to see …". */
  to: string;
  /** Where the box sits; the page places it. */
  className?: string;
}) {
  if (leagues.length === 0) return null;
  const names = new Intl.ListFormat("en-US").formatToParts(
    leagues.map((l) => l.league.name),
  );
  // The list's parts name the leagues in order; two leagues can share a name.
  const named = names.flatMap((part, i) =>
    part.type === "element" ? [i] : [],
  );
  return (
    <CouldntCheck
      as="p"
      className={cn(
        "mb-3 rounded-md p-3 text-sm text-muted-foreground",
        className,
      )}
    >
      Pick your team in{" "}
      {names.map((part, i) => {
        const league = leagues[named.indexOf(i)]?.league;
        return (
          // oxlint-disable-next-line react/no-array-index-key -- a fixed list of words
          <Fragment key={i}>
            {league ? (
              <Link to={leaguePath(league)} className="underline">
                {part.value}
              </Link>
            ) : (
              part.value
            )}
          </Fragment>
        );
      })}{" "}
      {to}
    </CouldntCheck>
  );
}
