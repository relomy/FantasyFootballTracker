import { moveDetail, moveSummary, playerMoves } from "@/lib/playerMoves";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import { leagueKey, useActivityForLeagues } from "@/queries/activity";
import type { ConfiguredLeague } from "@/types/dtos";
import { PageSection } from "./PageSection";

const WEEKS = 4;

const shortDate = (at: string, timeZone?: string) =>
  new Intl.DateTimeFormat("en-US", {
    month: "short",
    day: "numeric",
    timeZone,
  }).format(new Date(at));

const lowerFirst = (s: string) => s.charAt(0).toLowerCase() + s.slice(1);

type Props = {
  playerId: string;
  leagues: ConfiguredLeague[];
  /** The list of leagues itself; with it unread, no move can be ruled out. */
  leaguesPending?: boolean;
  leaguesFailed?: boolean;
  meta: LeagueMetaMap;
  /** Defaults to the viewer's own zone; tests pin one. */
  timeZone?: string;
};

/** The player's moves across the configured leagues, newest first. */
export function LeagueMoves({
  playerId,
  leagues,
  leaguesPending,
  leaguesFailed,
  meta,
  timeZone,
}: Props) {
  const results = useActivityForLeagues(leagues, WEEKS);
  const failed = leagues.filter((_, i) => results[i]?.isError);
  const loading = leaguesPending || results.some((r) => r.isPending);
  const rows = leagues
    .flatMap((league, i) =>
      playerMoves(results[i]?.data ?? [], playerId).map(({ entry, move }) => ({
        entry,
        move,
        league,
      })),
    )
    .toSorted((a, b) => Date.parse(b.entry.at) - Date.parse(a.entry.at));
  const empty =
    !loading && !leaguesFailed && failed.length === 0 && rows.length === 0;
  return (
    <PageSection title={`Moves in your leagues, last ${WEEKS} weeks`}>
      <div className="text-[14.5px] leading-snug text-muted-foreground">
        {rows.length > 0 && (
          <ul>
            {rows.map(({ league, entry, move }) => {
              const detail = moveDetail(entry);
              return (
                <li
                  key={`${leagueKey(league)}:${entry.id}`}
                  className="border-t border-border py-[9px] first:border-0"
                >
                  <b
                    title={league.name}
                    className="font-semibold text-foreground"
                  >
                    <span aria-hidden="true">
                      {meta[leagueKey(league)]?.code}
                    </span>
                    <span className="sr-only">{league.name}</span>
                  </b>{" "}
                  {`${lowerFirst(moveSummary(entry, move))}, `}
                  <time dateTime={entry.at}>
                    {shortDate(entry.at, timeZone)}
                  </time>
                  {detail && `, ${detail}`}
                </li>
              );
            })}
          </ul>
        )}
        {leaguesFailed && (
          <p className="py-1">
            Couldn't load your leagues, so we couldn't check for moves.
          </p>
        )}
        {failed.map((l) => (
          <p key={leagueKey(l)} role="alert" className="py-1">
            {`Couldn't load moves from ${l.name}`}
          </p>
        ))}
        {loading && <p className="py-1">Loading…</p>}
        {empty && <p>No moves in the last {WEEKS} weeks.</p>}
      </div>
    </PageSection>
  );
}
