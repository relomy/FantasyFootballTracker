import { useState } from "react";
import { sectionLabel } from "@/components/sectionLabel";
import { Button } from "@/components/ui/button";
import {
  ACTIVITY_TYPE_LABEL,
  activitySides,
  formatActivityTime,
  groupActivityByDay,
  type ActivitySide,
} from "@/lib/activity";
import type { ActivityEntry } from "@/types/dtos";

const LIMIT = 8;

type Props = {
  /** Undefined while loading. */
  entries: ActivityEntry[] | undefined;
  /** Why the feed could not be read; it is never shown as an empty feed. */
  error: string | null;
  viewingTeamId: string | null;
  /** Names for teams a pick-only trade mentions by id (picks carry no name). */
  teamNames?: Record<string, string>;
  /** Defaults to the viewer's own zone; tests pin one. */
  timeZone?: string;
  /** Defaults to the current time; tests pin it. */
  now?: Date;
};

function TeamName({ side, mine }: { side: ActivitySide; mine: boolean }) {
  return (
    <>
      {side.teamName}
      {mine && <span className="ml-1 text-yours">(you)</span>}
    </>
  );
}

function SideMoves({ side }: { side: ActivitySide }) {
  return (
    <>
      {side.moves.map((m) => (
        <span
          key={`${m.kind}:${m.player.playerId}`}
          className={m.kind === "add" ? "block" : "block text-muted-foreground"}
        >
          <span
            className={`mr-1 font-semibold ${m.kind === "add" ? "text-being-added" : "text-being-dropped"}`}
          >
            {m.kind === "add" ? "+" : "−"}
          </span>
          {m.player.fullName}
        </span>
      ))}
      {side.picks.map((p) => (
        <span key={`${p.season}:${p.round}`} className="block">
          <span className="mr-1 font-semibold text-being-added">+</span>
          {`${p.season} round ${p.round} pick`}
        </span>
      ))}
    </>
  );
}

function Side({
  side,
  mine,
  grouped,
}: {
  side: ActivitySide;
  mine: boolean;
  /** A trade's sides are labelled groups; other moves read as plain blocks. */
  grouped: boolean;
}) {
  return (
    <div
      className={grouped ? "min-w-0" : "mt-1 min-w-0"}
      role={grouped ? "group" : undefined}
      aria-label={grouped ? side.teamName : undefined}
    >
      <p className="text-xs font-semibold text-muted-foreground">
        <TeamName side={side} mine={mine} />
      </p>
      <SideMoves side={side} />
    </div>
  );
}

function Row({
  entry,
  viewingTeamId,
  teamNames,
  timeZone,
}: {
  entry: ActivityEntry;
  viewingTeamId: string | null;
  teamNames: Record<string, string> | undefined;
  timeZone: string | undefined;
}) {
  const sides = activitySides(entry, teamNames);
  const isMine = (s: ActivitySide) =>
    viewingTeamId !== null && s.teamId === viewingTeamId;
  const isTrade = entry.type === "trade";
  return (
    <li className="border-t border-border py-2 text-sm">
      <div className="flex flex-wrap items-center gap-x-2 text-xs text-muted-foreground">
        <time dateTime={entry.at}>
          {formatActivityTime(entry.at, timeZone)}
        </time>
        <span
          data-testid="activity-type"
          className="font-semibold text-foreground"
        >
          {ACTIVITY_TYPE_LABEL[entry.type]}
        </span>
        {entry.status === "pending" && (
          <span className="rounded-full bg-wait-cell px-2 text-wait-cell-foreground">
            Pending
          </span>
        )}
        {typeof entry.bidAmount === "number" && entry.bidAmount > 0 && (
          <span className="ml-auto">${entry.bidAmount}</span>
        )}
      </div>
      <div className={isTrade ? "mt-1 space-y-1" : undefined}>
        {sides.map((s) => (
          <Side key={s.teamId} side={s} mine={isMine(s)} grouped={isTrade} />
        ))}
      </div>
    </li>
  );
}

function Body({
  entries,
  error,
  showAll,
  viewingTeamId,
  teamNames,
  timeZone,
  now,
}: Omit<Props, "now"> & { showAll: boolean; now: Date }) {
  if (error !== null) {
    return (
      <p
        role="alert"
        className="rounded-md border border-dashed border-unchecked p-2 text-sm"
      >
        {`Couldn't load recent activity: ${error}`}
      </p>
    );
  }
  if (entries === undefined) {
    return <p className="text-sm text-muted-foreground">Loading…</p>;
  }
  if (entries.length === 0) {
    return (
      <p className="text-sm text-muted-foreground">
        No moves in the last two weeks.
      </p>
    );
  }
  const days = groupActivityByDay(
    showAll ? entries : entries.slice(0, LIMIT),
    now,
    timeZone,
  );
  return (
    <div>
      {days.map((d) => (
        <section key={d.key} aria-labelledby={`activity-day-${d.key}`}>
          <h3
            id={`activity-day-${d.key}`}
            className={`mt-3 first:mt-0 ${sectionLabel}`}
          >
            {d.label}
          </h3>
          <ul>
            {d.entries.map((e) => (
              <Row
                key={e.id}
                entry={e}
                viewingTeamId={viewingTeamId}
                teamNames={teamNames}
                timeZone={timeZone}
              />
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}

/** Every complete or pending move in the league this NFL week and last, newest first. */
export function RecentActivity(props: Props) {
  const [showAll, setShowAll] = useState(false);
  const [now] = useState(() => props.now ?? new Date());
  const total = props.error === null ? (props.entries?.length ?? 0) : 0;
  return (
    <section
      aria-labelledby="activity-h"
      className="rounded-xl border border-border bg-card p-5"
    >
      <h2 id="activity-h" className={`mb-3 ${sectionLabel}`}>
        Recent activity
      </h2>
      <Body {...props} now={now} showAll={showAll} />
      {!showAll && total > LIMIT && (
        <Button
          variant="outline"
          className="mt-3 min-h-11 w-full"
          onClick={() => setShowAll(true)}
        >
          {`Show all ${total}`}
        </Button>
      )}
    </section>
  );
}
