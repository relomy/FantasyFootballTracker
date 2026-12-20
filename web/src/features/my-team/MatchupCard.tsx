import { PositionPill } from "@/components/PositionPill";
import { sectionLabel } from "@/components/sectionLabel";
import { groupByPos } from "@/lib/format";
import type { Matchup } from "@/types/dtos";

type Props = {
  /** Undefined while loading. */
  matchup: Matchup | undefined;
  /** Why the matchup could not be read; it is never shown as "no opponent". */
  error: string | null;
};

function MatchupBody({ matchup, error }: Props) {
  if (error) {
    return (
      <p className="text-sm text-muted-foreground">
        This week&apos;s opponent is unavailable right now.
      </p>
    );
  }
  if (!matchup) {
    return <p className="text-sm text-muted-foreground">Loading opponent…</p>;
  }
  const { opponent, starters, week } = matchup;
  if (!opponent) {
    return (
      <p className="text-sm text-muted-foreground">
        No opponent found for this week yet. It shows here once the league sets
        its schedule.
      </p>
    );
  }
  return (
    <>
      <div className="flex flex-wrap items-baseline justify-between gap-x-3">
        <p className="text-lg font-semibold">{opponent.name}</p>
        <p className="text-xs text-muted-foreground">
          {opponent.owner}
          {week !== null && ` · Week ${week}`}
        </p>
      </div>
      {starters.length === 0 ? (
        <p className="mt-3 text-sm text-muted-foreground">
          No starters set for this week.
        </p>
      ) : (
        <ul
          aria-label="Opponent starters"
          className="mt-3 gap-x-6 sm:columns-2"
        >
          {groupByPos(starters)
            .flatMap(([, ps]) => ps)
            .map((p) => (
              <li
                key={p.playerId}
                className="flex break-inside-avoid items-center gap-2 border-t border-border py-1.5 text-sm"
              >
                <PositionPill position={p.position} />
                <span className="min-w-0 truncate font-medium">
                  {p.fullName}
                </span>
                <span className="ml-auto font-mono text-xs text-muted-foreground">
                  {p.nflTeam || "FA"}
                </span>
              </li>
            ))}
        </ul>
      )}
    </>
  );
}

/** This week's opponent for the Viewing as team: name, owner and starters, or a neutral state. */
export function MatchupCard({ matchup, error }: Props) {
  return (
    <section
      aria-labelledby="matchup-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h2 id="matchup-h" className={`mb-2 ${sectionLabel}`}>
        This week&apos;s opponent
      </h2>
      <MatchupBody matchup={matchup} error={error} />
    </section>
  );
}
