import { useId } from "react";
import { Button } from "@/components/ui/button";
import { useChosenRow } from "@/hooks/useChosenRow";
import { lineupAttention } from "@/lib/lineupAttention";
import { initialName } from "@/lib/shortName";
import { cn } from "@/lib/utils";
import { pairStarters } from "@/lib/weekPairing";
import { useMatchupQuery } from "@/queries/matchup";
import type {
  DefenseRankReason,
  MatchupScores,
  Player,
  RosterPlayer,
  TeamWithPlayers,
} from "@/types/dtos";
import { columns, MatchupRow } from "./MatchupRow";
import { ReadFailed } from "./ReadFailed";
import { ScoresRefresh } from "./ScoresRefresh";

const quiet = "pt-4 text-[0.9375rem] text-muted-foreground";

/** What the list says once when Defense ranks couldn't be had for players in it. */
function DefenseFooter({ players }: { players: (Player | RosterPlayer)[] }) {
  const ranks = players.map((p) => p.opponentDefense);
  const unknown = (reason: DefenseRankReason) =>
    ranks.some((r) => r?.state === "unknown" && r.reason === reason);
  return (
    <div className="text-[0.8125rem] text-muted-foreground">
      {unknown("readFailed") && (
        <p className="pt-3">Couldn't load defense ranks.</p>
      )}
      {unknown("teamUnmatched") && (
        <p className="pt-3">Couldn't check defense ranks for some players.</p>
      )}
    </div>
  );
}

function Score({ points }: { points: number | null }) {
  return (
    <p className="type-title pt-1">
      {points === null ? (
        <>
          <span aria-hidden="true">–</span>
          <span className="sr-only">No score yet</span>
        </>
      ) : (
        points.toFixed(2)
      )}
    </p>
  );
}

/** The two teams, with each score under its name where scores are offered. */
function Heading({
  mine,
  theirs,
  scores,
}: {
  mine: string;
  theirs: string;
  scores: MatchupScores | null | undefined;
}) {
  return (
    <div
      className={cn(
        columns,
        "pb-2 text-base leading-tight font-bold wrap-break-word",
        scores ? "items-baseline-last" : "items-end pt-3",
      )}
    >
      <div className="min-w-0 text-right">
        <h3 className="text-yours">{mine}</h3>
        {scores && <Score points={scores.yours} />}
      </div>
      <span className="text-center text-[0.8125rem] font-semibold text-muted-foreground">
        vs
      </span>
      <div className="min-w-0">
        <h3 className="text-heading">{theirs}</h3>
        {scores && <Score points={scores.theirs} />}
      </div>
    </div>
  );
}

/** The week, with the scores' time and Refresh where scores are offered. */
function WeekLine({
  matchup,
}: {
  matchup: ReturnType<typeof useMatchupQuery>;
}) {
  const week = matchup.data?.week ?? null;
  if (matchup.data?.scores)
    return (
      <ScoresRefresh
        week={week}
        updatedAt={matchup.dataUpdatedAt}
        isFetching={matchup.isFetching}
        failed={matchup.error !== null}
        onRefresh={() => void matchup.refetch()}
      />
    );
  if (week === null) return null;
  return (
    <p className="pt-3 text-center text-[0.8125rem] text-muted-foreground">
      Week {week}
    </p>
  );
}

/** What the lineups above can't show. */
function Notes({
  theirs,
  theirsEmpty,
  unplaced,
}: {
  theirs: string;
  theirsEmpty: boolean;
  unplaced: RosterPlayer[];
}) {
  return (
    <>
      {theirsEmpty && (
        <p className={quiet}>{theirs} has no starters set this week.</p>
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
  const [chosen, choose] = useChosenRow();
  const id = useId();
  // With scores on screen, a failed refresh keeps them and the lineups.
  if (matchup.error && !matchup.data?.scores)
    return (
      <ReadFailed
        message="Couldn't load this week's opponent."
        onRetry={() => void matchup.refetch()}
      />
    );
  if (!matchup.data) return <p className={quiet}>Loading opponent…</p>;
  const { opponent, starters, scores } = matchup.data;
  if (!opponent) return <p className={quiet}>No opponent this week.</p>;
  const { unplaced } = lineupAttention(mine.players);
  const pairs = pairStarters(mine.players, starters);
  return (
    <>
      <WeekLine matchup={matchup} />
      <Heading mine={mine.team.name} theirs={opponent.name} scores={scores} />
      <ul className="divide-y divide-border border-t border-border">
        {pairs.map((pair) => {
          const key = `${pair.mine?.playerId}:${pair.theirs?.playerId}`;
          return (
            <MatchupRow
              key={key}
              pair={pair}
              open={chosen === key}
              detailsId={`${id}-${key}`}
              onChoose={(button) => choose(key, button)}
            />
          );
        })}
      </ul>
      <DefenseFooter
        players={pairs
          .flatMap((pair) => [pair.mine, pair.theirs])
          .filter((p) => p !== null)}
      />
      <Notes
        theirs={opponent.name}
        theirsEmpty={starters.length === 0}
        unplaced={unplaced}
      />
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
