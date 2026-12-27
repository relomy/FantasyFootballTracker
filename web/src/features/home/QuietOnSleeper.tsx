import { CouldntCheck } from "@/components/CouldntCheck";
import { LoadingState } from "@/components/LoadStates";
import { PlayerRows } from "@/features/player-rows/PlayerRows";
import { openToYou } from "@/features/player-rows/trendingRows";
import { useVerdictStandings } from "@/features/standing/useStandings";
import { DEFAULT_PANEL, panelOf } from "@/lib/expertPanels";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { ConfiguredLeague, WaiverRankEntry } from "@/types/dtos";
import { CapNote } from "./CapNote";
import { MISSING } from "./missing";
import type { InView } from "@/lib/leagueMeta";
import { quietPlayers } from "./quietPlayers";
import type { TodaysList } from "./useTodaysMoves";

const SHOWN = 5;

const order = () => {
  const { label, plural } = panelOf(DEFAULT_PANEL);
  return `In the ${label}${plural ? "'" : "'s"} order`;
};

const addedIn = (adds: TodaysList) => {
  if (adds.state === "failed") return null;
  if (adds.state === "loading") return "loading";
  return new Set(adds.section.items.map((i) => i.player.playerId));
};

function Rows({
  entries,
  leagues,
  view,
  unread,
}: {
  entries: WaiverRankEntry[];
  leagues: ConfiguredLeague[];
  view: InView;
  unread: boolean;
}) {
  const standingOf = useVerdictStandings(leagues);
  const rows = entries.flatMap((entry) =>
    entry.player
      ? [
          {
            player: entry.player,
            leagues: view.leagues.map((l) => ({
              ...l,
              ...standingOf(entry, l.league),
            })),
          },
        ]
      : [],
  );
  const open = rows.filter(openToYou);
  if (open.length > 0)
    return (
      <>
        <PlayerRows rows={open.slice(0, SHOWN)} chips="open" />
        <CapNote shown={SHOWN} total={open.length} />
      </>
    );
  const gaps = rows.some((r) =>
    r.leagues.some((l) => l.state?.state === "unknown"),
  );
  const none = `No one ranked by both experts is open and quiet in ${view.code ?? "your leagues"}.`;
  return (
    <p className="border-t border-border px-4 py-[18px] text-muted-foreground">
      {unread
        ? "We found no one, but couldn't check everything."
        : gaps
          ? "We found no one, but couldn't check every league."
          : none}
    </p>
  );
}

/** Players both Expert panels rank, open in a league in view and not being added today. */
export function QuietOnSleeper({
  adds,
  leagues,
  view,
}: {
  adds: TodaysList;
  /** Every configured league. */
  leagues: ConfiguredLeague[];
  view: InView;
}) {
  const quiet = quietPlayers(addedIn(adds), {
    fantasyFootballers: useWaiverRanks("fantasyFootballers"),
    fantasyPros: useWaiverRanks("fantasyPros"),
  });
  if (quiet.state === "missing")
    return (
      <CouldntCheck as="p" className={MISSING}>
        {quiet.said.join(" ")}
      </CouldntCheck>
    );
  if (quiet.state === "loading")
    return (
      <div className="px-4 pb-3">
        <LoadingState label="Loading the experts' ranks…" />
      </div>
    );
  return (
    <>
      <p className="px-4 pt-1 pb-2.5 text-sm text-muted-foreground">
        {order()}
      </p>
      {quiet.notes.length > 0 && (
        <CouldntCheck as="p" className={MISSING}>
          {quiet.notes.join(" ")}
        </CouldntCheck>
      )}
      <Rows
        entries={quiet.entries}
        leagues={leagues}
        view={view}
        unread={quiet.unread}
      />
    </>
  );
}
