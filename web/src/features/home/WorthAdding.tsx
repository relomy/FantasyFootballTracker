import { CouldntCheck } from "@/components/CouldntCheck";
import { SignalNotices } from "@/components/SignalNotices";
import { LoadingState } from "@/components/LoadStates";
import { PlayerRows, type PlayerRow } from "@/features/player-rows/PlayerRows";
import {
  largestCount,
  openToYou,
  trendingRows,
} from "@/features/player-rows/trendingRows";
import { useTrendingStandings } from "@/features/standing/useStandings";
import type { ConfiguredLeague, TrendingSection } from "@/types/dtos";
import { CapNote } from "./CapNote";
import { MISSING } from "./missing";
import { nothingIn, type InView } from "@/lib/leagueMeta";
import type { TodaysList } from "./useTodaysMoves";

const SHOWN = 6;

function emptyText(rows: PlayerRow[], { code }: InView) {
  const gaps = rows.some((r) =>
    r.leagues.some((l) => l.state?.state === "unknown"),
  );
  if (!gaps) return `Nothing worth adding in ${nothingIn(code)} right now.`;
  return code
    ? `Couldn't check ${code}, so we can't say what's worth adding there.`
    : "We found nothing worth adding, but couldn't check every league.";
}

function Rows({
  section,
  leagues,
  view,
}: {
  section: TrendingSection;
  leagues: ConfiguredLeague[];
  view: InView;
}) {
  const standingOf = useTrendingStandings(leagues);
  const rows = trendingRows(section, view.leagues, standingOf);
  const worth = rows.filter(openToYou).toSorted((a, b) => b.count - a.count);
  return (
    <>
      <div className="px-4">
        <SignalNotices section={section} />
      </div>
      {worth.length > 0 ? (
        <>
          <PlayerRows
            rows={worth.slice(0, SHOWN)}
            chips="open"
            heat={{ direction: "add", max: largestCount(section) }}
          />
          <CapNote shown={SHOWN} total={worth.length} />
        </>
      ) : (
        <p className="border-t border-border px-4 py-[18px] text-muted-foreground">
          {emptyText(rows, view)}
        </p>
      )}
    </>
  );
}

/** Today's most added players who are open in a league in view. */
export function WorthAdding({
  adds,
  ...rest
}: {
  adds: TodaysList;
  /** Every configured league. */
  leagues: ConfiguredLeague[];
  view: InView;
}) {
  if (adds.state === "failed")
    return (
      <CouldntCheck as="p" className={MISSING}>
        Couldn't check Sleeper's adds, so we can't say what's worth adding.
      </CouldntCheck>
    );
  if (adds.state === "loading")
    return (
      <div className="px-4">
        <LoadingState label="Loading Sleeper's adds…" />
      </div>
    );
  return <Rows section={adds.section} {...rest} />;
}
