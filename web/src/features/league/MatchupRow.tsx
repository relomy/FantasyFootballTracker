// One position of This week: your starter beside your opponent's. A row with a Defense rank is a
// button that opens what the ranks mean.
import { ChevronDown } from "lucide-react";
import { ByeNote, InjuryNote } from "@/features/my-team/PlayerMarks";
import { ordinal } from "@/lib/format";
import { rosterInjury, SEVERITY_TONE } from "@/lib/injury";
import { matchupEase } from "@/lib/matchupEase";
import { initialName } from "@/lib/shortName";
import { cn } from "@/lib/utils";
import type { Pairing } from "@/lib/weekPairing";
import type { OpponentDefense, Player, RosterPlayer } from "@/types/dtos";

export const columns =
  "grid grid-cols-[minmax(0,1fr)_40px_minmax(0,1fr)] gap-x-2.5 items-center";

const EASE_TONE = { Easy: "text-add-now", Tough: "text-heading" };

// How the points sentence names who they were scored by.
const SCORERS: Record<string, string> = {
  K: "kickers",
  DEF: "defenses",
  DST: "defenses",
};

type Ranked = { player: RosterPlayer | Player; defense: OpponentDefense };

function ranked(player: RosterPlayer | Player | null): Ranked[] {
  const defense = player?.opponentDefense;
  return player && defense?.state === "known" && defense.value
    ? [{ player, defense: defense.value }]
    : [];
}

/** " · Easy" or " · Tough", and nothing for a middling rank. */
function Ease({ rank }: { rank: number }) {
  const ease = matchupEase(rank);
  if (!ease) return null;
  return (
    <>
      {" · "}
      <span className={cn("font-semibold", EASE_TONE[ease])}>{ease}</span>
    </>
  );
}

function tone(player: RosterPlayer | Player): string | undefined {
  const injury = rosterInjury(player.injuryStatus);
  if (injury) return SEVERITY_TONE[injury.severity];
  const bye = player.byeThisWeek;
  return bye?.state === "known" && bye.value ? "text-wait" : undefined;
}

function Side({
  player,
  className,
}: {
  player: RosterPlayer | Player | null;
  className?: string;
}) {
  if (!player) return <span />;
  return (
    <span
      className={cn(
        "block py-1 text-[0.96875rem] leading-tight font-medium wrap-break-word",
        className,
        tone(player),
      )}
    >
      {initialName(player.fullName, player.position)}
      <span className="block text-[0.78125rem] empty:hidden">
        <InjuryNote status={player.injuryStatus} />{" "}
        <ByeNote bye={player.byeThisWeek} />{" "}
        {ranked(player).map(({ defense }) => (
          <span
            key={defense.opponent}
            className="font-normal whitespace-nowrap text-muted-foreground"
          >
            vs {defense.opponent}
            <Ease rank={defense.rank} />
          </span>
        ))}
      </span>
    </span>
  );
}

function Matchup({ player, defense }: Ranked) {
  const { opponent, rank, pointsAllowed } = defense;
  const scorers = SCORERS[player.position] ?? `${player.position}s`;
  return (
    <p>
      <strong className="font-bold text-heading">
        {initialName(player.fullName, player.position)} vs {opponent}
      </strong>
      <Ease rank={rank} />
      <span className="block">
        {pointsAllowed == null
          ? `${opponent} against ${scorers}: `
          : `${opponent} allows ${pointsAllowed.toFixed(1)} points a game to ${scorers}: `}
        <span className="whitespace-nowrap">{ordinal(rank)} of 32.</span>
      </span>
    </p>
  );
}

function Details({ id, players }: { id: string; players: Ranked[] }) {
  // A row is one position, so its players share the average.
  const average = players[0]?.defense.averagePointsAllowed;
  return (
    <div
      id={id}
      className="mb-2.5 space-y-2 rounded-[10px] bg-card px-3.5 py-3 text-[0.875rem] leading-snug"
    >
      {players.map((p) => (
        <Matchup key={p.player.playerId} {...p} />
      ))}
      <p className="text-[0.8125rem] text-muted-foreground">
        {average != null &&
          `The average defense allows ${average.toFixed(1)}. `}
        32nd allows the most, so it's the easiest matchup. From ESPN.
      </p>
    </div>
  );
}

export function MatchupRow({
  pair,
  open,
  detailsId,
  onChoose,
}: {
  pair: Pairing;
  open: boolean;
  detailsId: string;
  onChoose: (button: HTMLElement) => void;
}) {
  const players = [...ranked(pair.mine), ...ranked(pair.theirs)];
  const opens = players.length > 0;
  const cells = (
    <>
      <Side player={pair.mine} className="text-right" />
      <span className="flex h-[26px] items-center justify-center gap-0.5 rounded-md bg-muted text-xs font-semibold [font-stretch:80%]">
        {pair.position}
        {opens && (
          <ChevronDown
            aria-hidden="true"
            className={cn(
              "size-2.5 shrink-0 transition-transform motion-reduce:transition-none",
              open && "rotate-180",
            )}
          />
        )}
      </span>
      <Side player={pair.theirs} />
    </>
  );
  if (!opens) return <li className={cn(columns, "min-h-[38px]")}>{cells}</li>;
  return (
    <li>
      <button
        type="button"
        aria-expanded={open}
        aria-controls={open ? detailsId : undefined}
        onClick={(e) => onChoose(e.currentTarget)}
        className={cn(columns, "min-h-11 w-full text-left")}
      >
        {cells}
      </button>
      {open && <Details id={detailsId} players={players} />}
    </li>
  );
}
