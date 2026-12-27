// Your players, on any team you have picked, that Sleeper managers are dropping or adding today.
// The two are listed apart and never netted.
import { useState } from "react";
import { LoadingState } from "@/components/LoadStates";
import { PickTeam } from "@/components/PickTeam";
import type { DetailsLeague } from "@/features/player-details/PlayerDetailsCard";
import { SignalNotices } from "@/components/SignalNotices";
import {
  PlayerRows,
  type Direction,
  type PlayerRow,
} from "@/features/player-rows/PlayerRows";
import { trendingRows } from "@/features/player-rows/trendingRows";
import {
  useTrendingStandings,
  type StandingOf,
} from "@/features/standing/useStandings";
import type { LabelledLeague } from "@/lib/leagueMeta";
import type {
  ConfiguredLeague,
  TrendingPlayer,
  TrendingSection,
} from "@/types/dtos";
import { Missing } from "./Missing";
import type { InView } from "./inView";
import type { MyTeam, MyTeams } from "./useMyTeams";
import type { TodaysList } from "./useTodaysMoves";

const SHOWN = 5;

/** The players in a list who are on your team in a league in view, biggest first. */
function yoursIn(
  section: TrendingSection,
  view: InView,
  teams: MyTeam[],
  standingOf: StandingOf<TrendingPlayer>,
): PlayerRow[] {
  const onMyTeam = (key: string, playerId: string) =>
    teams
      .find((t) => t.key === key)
      ?.team?.players.some((p) => p.playerId === playerId) ?? false;
  return trendingRows(section, view.leagues, standingOf)
    .map(({ player, count, leagues }) => ({
      player,
      count,
      // The roster just read says what is yours, whatever the trending summary counted.
      leagues: leagues.map((l) =>
        onMyTeam(l.key, player.playerId) ? asMine(l) : l,
      ),
    }))
    .filter((row) => row.leagues.some((l) => l.state?.state === "mine"))
    .toSorted((a, b) => b.count - a.count);
}

const asMine = (l: DetailsLeague): DetailsLeague => ({
  ...l,
  mineUnchecked: false,
  state: {
    provider: l.league.provider,
    leagueId: l.league.leagueId,
    state: "mine",
  },
});

function List({
  rows,
  direction,
  max,
}: {
  rows: PlayerRow[];
  direction: Direction;
  max: number;
}) {
  const [all, setAll] = useState(false);
  if (rows.length === 0) return null;
  return (
    <>
      <PlayerRows
        rows={all ? rows : rows.slice(0, SHOWN)}
        chips="yours"
        heat={{ direction, max }}
        age
      />
      {rows.length > SHOWN && (
        <button
          type="button"
          aria-expanded={all}
          onClick={() => setAll((was) => !was)}
          className="min-h-11 w-full border-t border-border px-4 text-left text-[14.5px] font-semibold text-yours"
        >
          {all ? "Show fewer" : `Show all ${rows.length}`}
        </button>
      )}
    </>
  );
}

const WORDS = { drop: "drops", add: "adds" };

function Lists({
  lists,
  leagues,
  teams,
  view,
}: {
  lists: { direction: Direction; list: TodaysList }[];
  leagues: ConfiguredLeague[];
  teams: MyTeam[];
  view: InView;
}) {
  const standingOf = useTrendingStandings(leagues);
  const shown = lists.map(({ direction, list }) => ({
    direction,
    section: list.state === "ready" ? list.section : null,
    rows:
      list.state === "ready"
        ? yoursIn(list.section, view, teams, standingOf)
        : [],
  }));
  const failed = lists.filter((l) => l.list.state === "failed");
  const down = teams.filter((t) => !t.team);
  const max = Math.max(
    1,
    ...shown.flatMap((l) => l.rows.map((r) => r.count ?? 0)),
  );
  const none =
    failed.length === 0 &&
    down.length === 0 &&
    shown.every((l) => l.rows.length === 0);
  return (
    <>
      {failed.length > 0 && (
        <Missing
          said={`Couldn't check Sleeper's ${failed.map((l) => WORDS[l.direction]).join(" and ")}.`}
        />
      )}
      {down.length > 0 && (
        <Missing
          said={`Couldn't check your team in ${new Intl.ListFormat("en-US").format(down.map((t) => t.meta.code))}.`}
        />
      )}
      {shown.map(({ direction, section, rows }) => (
        <div key={direction}>
          {/* The adds' notices are already under Worth adding. */}
          {section && direction === "drop" && (
            <div className="px-4">
              <SignalNotices section={section} />
            </div>
          )}
          <List rows={rows} direction={direction} max={max} />
        </div>
      ))}
      {none && (
        <p className="border-t border-border px-4 py-[18px] text-muted-foreground">
          None of your players are on the move today.
        </p>
      )}
    </>
  );
}

export function OnTheMove({
  moves,
  mine,
  leagues,
  view,
}: {
  moves: { adds: TodaysList; drops: TodaysList };
  mine: MyTeams;
  /** Every configured league. */
  leagues: ConfiguredLeague[];
  view: InView;
}) {
  const inView = ({ key }: LabelledLeague) =>
    view.leagues.some((l) => l.key === key);
  const teams = mine.teams.filter(inView);
  const loading =
    mine.pending ||
    moves.adds.state === "loading" ||
    moves.drops.state === "loading";
  if (loading)
    return (
      <div className="px-4">
        <LoadingState label="Loading your players…" />
      </div>
    );
  return (
    <>
      <PickTeam
        leagues={mine.noTeam.filter(inView)}
        to="to see your players there."
      />
      {teams.length > 0 && (
        <Lists
          lists={[
            { direction: "drop", list: moves.drops },
            { direction: "add", list: moves.adds },
          ]}
          leagues={leagues}
          teams={teams}
          view={view}
        />
      )}
    </>
  );
}
