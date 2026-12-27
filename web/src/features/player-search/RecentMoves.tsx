import { sectionLabel } from "@/components/sectionLabel";
import { moveDetail, moveSummary, playerMoves } from "@/lib/playerMoves";
import { leagueKey, useActivityForLeagues } from "@/queries/activity";
import type { ConfiguredLeague } from "@/types/dtos";

const WEEKS = 4;

function shortDate(at: string, timeZone?: string): string {
  return new Intl.DateTimeFormat("en-US", {
    month: "short",
    day: "numeric",
    timeZone,
  }).format(new Date(at));
}

type Props = {
  playerId: string;
  leagues: ConfiguredLeague[];
  /** Defaults to the viewer's own zone; tests pin one. */
  timeZone?: string;
};

/** The player's adds, drops, waivers and trades across the configured leagues, newest first (each league's feed is merged and sorted here). */
export function RecentMoves({ playerId, leagues, timeZone }: Props) {
  const results = useActivityForLeagues(leagues, WEEKS);
  const failed = leagues.filter((_, i) => results[i]?.isError);
  const loading = results.some((r) => r.isPending);
  const rows = leagues
    .flatMap((league, i) =>
      playerMoves(results[i]?.data ?? [], playerId).map((r) => ({
        league,
        entry: r.entry,
        move: r.move,
      })),
    )
    .toSorted((a, b) => Date.parse(b.entry.at) - Date.parse(a.entry.at));
  const empty = !loading && failed.length === 0 && rows.length === 0;
  return (
    <section
      aria-labelledby="recent-moves-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h3 id="recent-moves-h" className={`mb-1 ${sectionLabel}`}>
        Recent activity (last {WEEKS} weeks)
      </h3>
      {rows.length > 0 && (
        <ul>
          {rows.map((r) => {
            const detail = moveDetail(r.entry);
            return (
              <li
                key={`${leagueKey(r.league)}:${r.entry.id}`}
                className="border-b border-border py-2 text-sm last:border-0"
              >
                {`${r.league.name} · ${moveSummary(r.entry, r.move)} · `}
                <time dateTime={r.entry.at} className="text-muted-foreground">
                  {shortDate(r.entry.at, timeZone)}
                </time>
                {detail && ` · ${detail}`}
              </li>
            );
          })}
        </ul>
      )}
      {failed.map((l) => (
        <p
          key={leagueKey(l)}
          role="alert"
          className="py-1 text-sm text-foreground"
        >
          {`Activity unavailable for ${l.name}`}
        </p>
      ))}
      {loading && (
        <p className="py-1 text-sm text-muted-foreground">Loading…</p>
      )}
      {empty && (
        <p className="text-sm text-muted-foreground">
          No moves in the last {WEEKS} weeks.
        </p>
      )}
    </section>
  );
}
