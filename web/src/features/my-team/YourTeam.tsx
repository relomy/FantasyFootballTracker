import { CouldntCheck } from "@/components/CouldntCheck";
import { Notice } from "@/components/SignalNotices";
import { useState } from "react";
import { Link } from "react-router-dom";
import { ExpertRanksLine } from "@/features/player-details/ExpertRanksLine";
import { playerLink, teamCode } from "@/lib/format";
import { nflTeamColor } from "@/lib/nflTeamColors";
import type { SleeperCount } from "@/lib/sleeperCounts";
import { benchNames, teamLineup, type PositionLineup } from "@/lib/teamLineup";
import { cn } from "@/lib/utils";
import { useGetPlayer } from "@/queries/playerSearch";
import type { RosterPlayer } from "@/types/dtos";
import { hasByeNote, hasInjuryNote } from "./hasNote";
import { ByeNote, Counts, InjuryNote } from "./PlayerMarks";
import { sectionHeading } from "./sectionHeading";
import type { Whose } from "./whose";

type CountsOf = (playerId: string) => SleeperCount[];

/** Team colour is decoration only: the team code is written beside it. */
function Stripe({ team }: { team: string }) {
  const color = nflTeamColor(team);
  return (
    <span
      aria-hidden="true"
      data-testid="team-stripe"
      className={cn(
        "absolute inset-y-[7px] left-[3px] w-1 rounded-sm",
        !color && "bg-input",
      )}
      style={color ? { backgroundColor: color } : undefined}
    />
  );
}

function Starter({
  player,
  countsOf,
  open,
  toggle,
}: {
  player: RosterPlayer;
  countsOf: CountsOf;
  open: boolean;
  toggle: () => void;
}) {
  return (
    <li className="min-w-0">
      <button
        type="button"
        aria-expanded={open}
        onClick={toggle}
        className={cn(
          "relative h-full min-h-[46px] w-full rounded-lg py-[5px] pr-1 pl-[13px] text-left wrap-break-word",
          open && "ring-2 ring-ring",
        )}
      >
        <Stripe team={player.nflTeam} />
        <span className="block text-[0.9375rem] leading-tight font-semibold text-heading [font-stretch:84%]">
          {player.fullName}
        </span>
        <span className="mt-px flex flex-wrap gap-x-1 text-[0.84375rem] leading-tight text-muted-foreground [font-stretch:92%]">
          <span>{teamCode(player.nflTeam)}</span>
          <InjuryNote status={player.injuryStatus} />
          <ByeNote bye={player.byeThisWeek} />
          <Counts counts={countsOf(player.playerId)} />
        </span>
      </button>
    </li>
  );
}

function Details({
  players,
  countsOf,
}: {
  players: RosterPlayer[];
  countsOf: CountsOf;
}) {
  return (
    <ul className="col-span-full my-1 divide-y divide-border overflow-hidden rounded-2xl bg-card">
      {players.map((p) => (
        <Detail key={p.playerId} player={p} countsOf={countsOf} />
      ))}
    </ul>
  );
}

function Detail({
  player: p,
  countsOf,
}: {
  player: RosterPlayer;
  countsOf: CountsOf;
}) {
  // Roster rows carry no age; the player's own record does. Left off until it is read.
  const age = useGetPlayer(p.playerId).data?.age;
  return (
    <li className="flex min-h-[60px] items-center gap-3 px-3.5 py-2">
      <span className="min-w-0 flex-1">
        <Link
          to={playerLink(p.playerId)}
          className="block text-base leading-tight font-semibold text-heading wrap-break-word hover:underline"
        >
          {p.fullName}
        </Link>
        <span className="flex flex-wrap gap-x-1.5 text-[0.84375rem] text-muted-foreground">
          <span>
            {p.position} {teamCode(p.nflTeam)}
            {age ? `, age ${age}` : ""}
          </span>
          <InjuryNote status={p.injuryStatus} />
          <ByeNote bye={p.byeThisWeek} />
        </span>
        <span className="block text-[0.84375rem] text-muted-foreground">
          <ExpertRanksLine player={p} />
        </span>
      </span>
      <span className="flex flex-col items-end text-[0.9375rem] [font-stretch:84%]">
        <Counts counts={countsOf(p.playerId)} />
      </span>
    </li>
  );
}

function BenchLine({
  players,
  countsOf,
  open,
  toggle,
}: {
  players: RosterPlayer[];
  countsOf: CountsOf;
  open: boolean;
  toggle: () => void;
}) {
  return (
    <button
      type="button"
      aria-expanded={open}
      onClick={toggle}
      className={cn(
        "col-start-2 min-h-11 w-full rounded-lg px-1 py-[7px] text-left text-[0.90625rem] leading-normal text-muted-foreground wrap-break-word",
        open && "ring-2 ring-ring",
      )}
    >
      Bench:{" "}
      {benchNames(players).map(({ player, name }, i) => (
        <span key={player.playerId}>
          {i > 0 && ", "}
          <span className="inline-block max-w-full">
            {name} <InjuryNote status={player.injuryStatus} parens />{" "}
            <ByeNote bye={player.byeThisWeek} />{" "}
            <Counts counts={countsOf(player.playerId)} />
          </span>
        </span>
      ))}
    </button>
  );
}

function Position({
  lineup: { position, starters, bench },
  countsOf,
  open,
  toggle,
}: {
  lineup: PositionLineup;
  countsOf: CountsOf;
  open: string | null;
  toggle: (key: string) => void;
}) {
  const openStarter = starters.find((p) => p.playerId === open);
  const benchKey = `bench:${position}`;
  return (
    <div className="grid grid-cols-[38px_minmax(0,1fr)] gap-x-1 border-t border-border px-4 pt-2 pb-1">
      <h3 className="pt-3 text-sm font-semibold text-muted-foreground">
        {position}
      </h3>
      {starters.length > 0 && (
        <ul
          aria-label={`${position} starters`}
          className="col-start-2 grid grid-cols-2 gap-x-1.5 gap-y-1"
        >
          {starters.map((p) => (
            <Starter
              key={p.playerId}
              player={p}
              countsOf={countsOf}
              open={open === p.playerId}
              toggle={() => toggle(p.playerId)}
            />
          ))}
        </ul>
      )}
      {openStarter && <Details players={[openStarter]} countsOf={countsOf} />}
      {bench.length > 0 && (
        <BenchLine
          players={bench}
          countsOf={countsOf}
          open={open === benchKey}
          toggle={() => toggle(benchKey)}
        />
      )}
      {open === benchKey && <Details players={bench} countsOf={countsOf} />}
    </div>
  );
}

// Each space comes with what follows it, so none is left before the next comma.
function ApartPlayer({
  player,
  name,
  counts,
  marks,
}: {
  player: RosterPlayer;
  name: string;
  counts: ReturnType<CountsOf>;
  marks?: boolean;
}) {
  return (
    <>
      <Link
        to={playerLink(player.playerId)}
        className="font-semibold text-foreground hover:underline"
      >
        {name}
      </Link>
      {marks && hasInjuryNote(player.injuryStatus) && (
        <>
          {" "}
          <InjuryNote status={player.injuryStatus} parens />
        </>
      )}
      {marks && hasByeNote(player.byeThisWeek) && (
        <>
          {" "}
          <ByeNote bye={player.byeThisWeek} />
        </>
      )}
      {counts.length > 0 && (
        <>
          {" "}
          <Counts counts={counts} />
        </>
      )}
    </>
  );
}

/** The players set apart from the lineup, named on one line. */
function ApartLine({
  label,
  players,
  countsOf,
  marks,
}: {
  label: string;
  players: RosterPlayer[];
  countsOf: CountsOf;
  /** Show injury and bye: these players may be starting. */
  marks?: boolean;
}) {
  if (players.length === 0) return null;
  return (
    <p className="px-4 pt-2.5 text-[0.9375rem] leading-relaxed text-muted-foreground">
      {label}{" "}
      {benchNames(players).map(({ player, name }, i) => (
        <span key={player.playerId}>
          {i > 0 && ", "}
          <ApartPlayer
            player={player}
            name={name}
            counts={countsOf(player.playerId)}
            marks={marks}
          />
        </span>
      ))}
    </p>
  );
}

/** A team by position: starters by name, the bench as one line each. */
export function YourTeam({
  players,
  countsOf,
  countsFailed,
  countsStale,
  whose,
  onChangeTeam,
  changeRef,
}: {
  players: RosterPlayer[];
  countsOf: CountsOf;
  countsFailed: boolean;
  countsStale: string[];
  whose: Whose;
  /** Offered only on your own team. */
  onChangeTeam: () => void;
  changeRef: (button: HTMLButtonElement | null) => void;
}) {
  const [open, setOpen] = useState<string | null>(null);
  const toggle = (key: string) => setOpen((was) => (was === key ? null : key));
  const { positions, reserve, unknown } = teamLineup(players);
  return (
    <section aria-labelledby="your-team-h" className="-mx-4 md:mx-0">
      <div className="px-4 pb-2.5">
        <h2 id="your-team-h" className={sectionHeading}>
          {whose === "yours" ? "Your team" : "Their team"}
        </h2>
        {whose === "yours" && (
          <button
            ref={changeRef}
            type="button"
            onClick={onChangeTeam}
            className="text-sm text-muted-foreground underline underline-offset-2 hover:text-foreground"
          >
            Not your team?
          </button>
        )}
        {countsFailed && (
          <CouldntCheck
            as="p"
            className="mt-2 px-3 py-2 text-sm text-muted-foreground"
          >
            Sleeper add and drop counts couldn't be loaded.
          </CouldntCheck>
        )}
        {countsStale.map((message) => (
          <Notice key={message} message={message} />
        ))}
      </div>
      {positions.map((lineup) => (
        <Position
          key={lineup.position}
          lineup={lineup}
          countsOf={countsOf}
          open={open}
          toggle={toggle}
        />
      ))}
      <ApartLine label="IR spots" players={reserve} countsOf={countsOf} />
      <ApartLine
        label="Lineup spot unknown"
        players={unknown}
        countsOf={countsOf}
        marks
      />
    </section>
  );
}
