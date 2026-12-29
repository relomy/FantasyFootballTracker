import { Button } from "@/components/ui/button";
import {
  ByeNote,
  DefenseNote,
  InjuryNote,
} from "@/features/my-team/PlayerMarks";
import { rosterInjury, SEVERITY_TONE } from "@/lib/injury";
import { lineupAttention } from "@/lib/lineupAttention";
import { initialName } from "@/lib/shortName";
import { cn } from "@/lib/utils";
import { pairStarters } from "@/lib/weekPairing";
import { useMatchupQuery } from "@/queries/matchup";
import type {
  DefenseRankReason,
  Player,
  RosterPlayer,
  TeamWithPlayers,
} from "@/types/dtos";
import { ReadFailed } from "./ReadFailed";

const columns =
  "grid grid-cols-[minmax(0,1fr)_40px_minmax(0,1fr)] gap-x-2.5 items-center";

const quiet = "pt-4 text-[0.9375rem] text-muted-foreground";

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
  if (!player) return <p />;
  return (
    <p
      className={cn(
        "py-1 text-[0.96875rem] leading-tight font-medium wrap-break-word",
        className,
        tone(player),
      )}
    >
      {initialName(player.fullName, player.position)}
      <span className="block text-[0.78125rem] empty:hidden">
        <InjuryNote status={player.injuryStatus} />{" "}
        <ByeNote bye={player.byeThisWeek} />{" "}
        <DefenseNote
          defense={player.opponentDefense}
          position={player.position}
        />
      </span>
    </p>
  );
}

/** What the list says once about the Defense ranks of the players in it. */
function DefenseFooter({ players }: { players: (Player | RosterPlayer)[] }) {
  const ranks = players.map((p) => p.opponentDefense);
  const unknown = (reason: DefenseRankReason) =>
    ranks.some((r) => r?.state === "unknown" && r.reason === reason);
  return (
    <div className="text-[0.8125rem] text-muted-foreground">
      {ranks.some((r) => r?.state === "known" && r.value) && (
        <p className="pt-3">
          Rank is by fantasy points allowed to the position, from ESPN. 1st
          allows the fewest, 32nd the most.
        </p>
      )}
      {unknown("readFailed") && (
        <p className="pt-3">Couldn't load defense ranks.</p>
      )}
      {unknown("teamUnmatched") && (
        <p className="pt-3">Couldn't check defense ranks for some players.</p>
      )}
    </div>
  );
}

function Pairs({
  provider,
  leagueId,
  mine,
}: {
  provider: string;
  leagueId: string;
  mine: TeamWithPlayers;
}) {
  const matchup = useMatchupQuery(provider, leagueId, mine.team.teamId);
  if (matchup.error)
    return (
      <ReadFailed
        message="Couldn't load this week's opponent."
        onRetry={() => void matchup.refetch()}
      />
    );
  if (!matchup.data) return <p className={quiet}>Loading opponent…</p>;
  const { opponent, starters, week } = matchup.data;
  if (!opponent) return <p className={quiet}>No opponent this week.</p>;
  const { unplaced } = lineupAttention(mine.players);
  const pairs = pairStarters(mine.players, starters);
  return (
    <>
      {week !== null && (
        <p className="pt-3 text-center text-[0.8125rem] text-muted-foreground">
          Week {week}
        </p>
      )}
      <div
        className={cn(
          columns,
          "items-end pt-3 pb-2 text-base leading-tight font-bold wrap-break-word",
        )}
      >
        <h3 className="min-w-0 text-right text-yours">{mine.team.name}</h3>
        <span className="text-center text-[0.8125rem] font-semibold text-muted-foreground">
          vs
        </span>
        <h3 className="min-w-0 text-heading">{opponent.name}</h3>
      </div>
      <ul className="divide-y divide-border border-t border-border">
        {pairs.map((pair) => (
          <li
            key={`${pair.mine?.playerId}:${pair.theirs?.playerId}`}
            className={cn(columns, "min-h-[38px]")}
          >
            <Side player={pair.mine} className="text-right" />
            <span className="grid h-[26px] place-items-center rounded-md bg-muted text-xs font-semibold [font-stretch:80%]">
              {pair.position}
            </span>
            <Side player={pair.theirs} />
          </li>
        ))}
      </ul>
      <DefenseFooter
        players={pairs
          .flatMap((pair) => [pair.mine, pair.theirs])
          .filter((p) => p !== null)}
      />
      {starters.length === 0 && (
        <p className={quiet}>{opponent.name} has no starters set this week.</p>
      )}
      {unplaced.length > 0 && (
        <p className={quiet}>
          Couldn't check whether{" "}
          {unplaced.map((p) => initialName(p.fullName, p.position)).join(", ")}{" "}
          {unplaced.length > 1 ? "are" : "is"} starting.
        </p>
      )}
    </>
  );
}

/** Your starters beside your opponent's. Always your own matchup. */
export function WeekTab({
  provider,
  leagueId,
  mine,
  onPickTeam,
}: {
  provider: string;
  leagueId: string;
  mine: TeamWithPlayers | undefined;
  onPickTeam: () => void;
}) {
  if (!mine)
    return (
      <div className={quiet}>
        <p>Pick your team to see your matchup.</p>
        <Button
          variant="secondary"
          className="mt-3 h-11 rounded-full px-4 text-[0.9375rem] font-semibold"
          onClick={onPickTeam}
        >
          Pick your team
        </Button>
      </div>
    );
  return <Pairs provider={provider} leagueId={leagueId} mine={mine} />;
}
