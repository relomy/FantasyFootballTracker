import { useState } from "react";
import { Button } from "@/components/ui/button";
import {
  activitySides,
  groupActivityByDay,
  type ActivitySide,
} from "@/lib/activity";
import { movesSummary } from "@/lib/leagueMoves";
import { bidText } from "@/lib/playerMoves";
import { cn } from "@/lib/utils";
import { RECENT_WEEKS, useActivityQuery } from "@/queries/activity";
import type { ActivityEntry, ActivityMove, Team } from "@/types/dtos";
import { ReadFailed } from "./ReadFailed";
import { Summary } from "./Summary";

const LIMIT = 8;

const quiet = "pt-4 text-[0.9375rem] text-muted-foreground";

const CHIP =
  "min-h-[34px] rounded-md px-2.5 py-[7px] text-[0.9375rem] leading-tight font-semibold wrap-break-word";

const TONE = {
  add: { sign: "+", chip: "bg-being-added/15 text-being-added" },
  drop: { sign: "−", chip: "bg-being-dropped/15 text-being-dropped" },
} as const;

const Pending = ({ entry }: { entry: ActivityEntry }) =>
  entry.status === "pending" && <span className="text-wait">Pending</span>;

function TeamName({ side, mine }: { side: ActivitySide; mine: boolean }) {
  return mine ? (
    <span className="text-yours">{side.teamName} (you)</span>
  ) : (
    <span>{side.teamName}</span>
  );
}

function Column({
  moves,
  kind,
}: {
  moves: ActivityMove[];
  kind: ActivityMove["kind"];
}) {
  const ofKind = moves.filter((m) => m.kind === kind);
  if (ofKind.length === 0)
    return (
      <div className={cn(CHIP, "bg-card font-normal text-muted-foreground")}>
        No {kind}
      </div>
    );
  const { sign, chip } = TONE[kind];
  return (
    <div className={cn(CHIP, chip)}>
      {ofKind.map((m) => (
        <span key={m.player.playerId} className="block">
          {sign} {m.player.fullName}
        </span>
      ))}
    </div>
  );
}

/** What one team added and dropped, side by side. */
function AddDrop({
  entry,
  side,
  mine,
  bid,
}: {
  entry: ActivityEntry;
  side: ActivitySide;
  mine: boolean;
  /** A claim's bid, as said; null on any other move. */
  bid: string | null;
}) {
  return (
    <div className="grid grid-cols-2 gap-[3px]">
      <p className="col-span-full flex flex-wrap items-baseline gap-x-2 pb-[3px] text-sm text-muted-foreground">
        <TeamName side={side} mine={mine} />
        <Pending entry={entry} />
        {entry.type === "commissioner" && <span>Commissioner</span>}
        {bid && <span className="ml-auto">{bid}</span>}
      </p>
      <Column moves={side.moves} kind="add" />
      <Column moves={side.moves} kind="drop" />
    </div>
  );
}

/** A trade isn't an add or a drop, so what a team got is neutral. */
function Got({ side, mine }: { side: ActivitySide; mine: boolean }) {
  const got = [
    ...side.moves
      .filter((m) => m.kind === "add")
      .map((m) => ({ key: m.player.playerId, text: m.player.fullName })),
    ...side.picks.map((p) => ({
      key: `${p.season}:${p.round}`,
      text: `${p.season} round ${p.round} pick`,
    })),
  ];
  const dropped = side.moves.filter((m) => m.kind === "drop");
  return (
    <>
      {got.length > 0 && (
        <div role="group" aria-label={`${side.teamName} got`}>
          <p className="pb-[3px] text-sm text-muted-foreground">
            <TeamName side={side} mine={mine} /> got
          </p>
          <ul className="grid gap-[3px]">
            {got.map((g) => (
              <li key={g.key} className={cn(CHIP, "bg-card")}>
                {g.text}
              </li>
            ))}
          </ul>
        </div>
      )}
      {dropped.length > 0 && (
        <div role="group" aria-label={`${side.teamName} dropped`}>
          <p className="pb-[3px] text-sm text-muted-foreground">
            <TeamName side={side} mine={mine} /> dropped
          </p>
          <Column moves={dropped} kind="drop" />
        </div>
      )}
    </>
  );
}

function Entry({
  entry,
  mineId,
  teamNames,
}: {
  entry: ActivityEntry;
  mineId: string | null;
  teamNames: Record<string, string>;
}) {
  const sides = activitySides(entry, teamNames);
  return (
    <li className="space-y-2 pb-3">
      {entry.type === "trade" ? (
        <>
          <p className="flex gap-x-2 text-sm font-semibold">
            <span>Trade</span>
            <Pending entry={entry} />
          </p>
          {sides.map((s) => (
            <Got key={s.teamId} side={s} mine={s.teamId === mineId} />
          ))}
        </>
      ) : (
        sides.map((s, i) => (
          <AddDrop
            key={s.teamId}
            entry={entry}
            side={s}
            mine={s.teamId === mineId}
            bid={
              i === 0 && entry.type === "waiverClaim"
                ? bidText(entry.bidAmount)
                : null
            }
          />
        ))
      )}
    </li>
  );
}

function Days({
  entries,
  mineId,
  teamNames,
}: {
  entries: ActivityEntry[];
  mineId: string | null;
  teamNames: Record<string, string>;
}) {
  return groupActivityByDay(entries).map((day) => (
    <section key={day.key} aria-labelledby={`moves-day-${day.key}`}>
      <h3
        id={`moves-day-${day.key}`}
        className="pt-3 pb-1.5 text-[0.84375rem] font-semibold text-muted-foreground"
      >
        {day.label}
      </h3>
      <ul>
        {day.entries.map((e) => (
          <Entry key={e.id} entry={e} mineId={mineId} teamNames={teamNames} />
        ))}
      </ul>
    </section>
  ));
}

/** The moves made this NFL week and last, newest first. */
export function MovesTab({
  provider,
  leagueId,
  teams,
  mineId,
}: {
  provider: string;
  leagueId: string;
  teams: Team[];
  mineId: string | null;
}) {
  const [all, setAll] = useState(false);
  const activity = useActivityQuery(provider, leagueId, true);
  if (activity.error)
    return (
      <ReadFailed
        message="Couldn't load recent moves."
        onRetry={() => void activity.refetch()}
      />
    );
  if (!activity.data) return <p className={quiet}>Loading moves…</p>;
  const entries = activity.data;
  // Picks carry team ids alone.
  const teamNames = Object.fromEntries(teams.map((t) => [t.teamId, t.name]));
  return (
    <>
      <Summary said={movesSummary(entries, RECENT_WEEKS, teamNames)} />
      <Days
        entries={all ? entries : entries.slice(0, LIMIT)}
        mineId={mineId}
        teamNames={teamNames}
      />
      {!all && entries.length > LIMIT && (
        <Button
          variant="outline"
          className="min-h-11 w-full"
          onClick={() => setAll(true)}
        >
          {`Show all ${entries.length}`}
        </Button>
      )}
    </>
  );
}
