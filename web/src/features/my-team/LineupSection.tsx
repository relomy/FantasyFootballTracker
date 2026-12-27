import { CouldntCheck } from "@/components/CouldntCheck";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { teamCode } from "@/lib/format";
import { INJURY_REASON_LABEL } from "@/lib/injuryReasons";
import {
  lineupAttention,
  type Flagged,
  type LineupAttention,
  type Problem,
} from "@/lib/lineupAttention";
import { benchNames } from "@/lib/teamLineup";
import { cn } from "@/lib/utils";
import type { RosterPlayer } from "@/types/dtos";
import { CardList, PlayerCard } from "./PlayerCard";
import { sectionHeading } from "./sectionHeading";
import { POSSESSIVE, type Whose } from "./whose";

const YOUR_TITLE = {
  fix: "Fix your lineup",
  check: "Check your lineup",
  clear: "No injuries in your lineup",
};

/** You can't act on their lineup, so theirs says what is wrong with it. */
function theirTitle({ verdict, starters }: LineupAttention): string {
  if (verdict === "clear") return "No injuries in their lineup";
  const hurt = starters.some((s) => s.injury);
  const byes = starters.some((s) => s.onBye);
  if (hurt && byes) return "Injuries and byes in their lineup";
  if (hurt) return "Injuries in their lineup";
  return byes ? "Byes in their lineup" : "Couldn't check all of their lineup";
}

const TONE: Record<Problem, string> = {
  cantPlay: "text-cant-play",
  bye: "text-wait",
  doubtful: "text-wait",
  questionable: "text-wait",
  unchecked: "text-muted-foreground",
};

function word({ problem, injury }: Flagged): string {
  if (problem === "bye") return "On bye";
  return injury?.label ?? "Couldn't check";
}

const names = (players: RosterPlayer[]) =>
  benchNames(players)
    .map((b) => b.name)
    .join(", ");

/** Who on the bench could step in; a player who couldn't be read is named apart. */
function coverText({ player, cover }: Flagged, whose: Whose): string {
  const bench = `${POSSESSIVE[whose]} bench`;
  const { healthy, unchecked } = cover;
  const said = [];
  if (healthy.length > 0) said.push(`Healthy on ${bench}: ${names(healthy)}`);
  else if (unchecked.length === 0)
    said.push(`No healthy ${player.position} on ${bench}`);
  if (unchecked.length > 0)
    said.push(`Couldn't check ${names(unchecked)} on ${bench}`);
  return said.join(". ");
}

function StarterCard({ flagged, whose }: { flagged: Flagged; whose: Whose }) {
  const { player, problem, notRead } = flagged;
  const failed = [
    notRead.injury && INJURY_REASON_LABEL[notRead.injury],
    notRead.bye && BYE_REASON_LABEL[notRead.bye],
  ].filter(Boolean);
  return (
    <PlayerCard
      player={player}
      unchecked={failed.length > 0}
      aside={<span className={cn(TONE[problem])}>{word(flagged)}</span>}
    >
      <span className="block">
        {player.position} {teamCode(player.nflTeam)}
      </span>
      {failed.length > 0 && <span className="block">{failed.join(". ")}</span>}
      <span className="block">{coverText(flagged, whose)}</span>
    </PlayerCard>
  );
}

/** The starters who need something done, ahead of everything else about the team. */
export function LineupSection({
  players,
  whose,
}: {
  players: RosterPlayer[];
  whose: Whose;
}) {
  const attention = lineupAttention(players);
  const { verdict, starters, unplaced } = attention;
  return (
    <section aria-labelledby="lineup-h" className="-mx-4 md:mx-0">
      <h2 id="lineup-h" className={cn("px-4 pb-2.5 md:px-0", sectionHeading)}>
        {whose === "yours" ? YOUR_TITLE[verdict] : theirTitle(attention)}
      </h2>
      {starters.length > 0 && (
        <CardList label="Starters needing attention">
          {starters.map((s) => (
            <StarterCard key={s.player.playerId} flagged={s} whose={whose} />
          ))}
        </CardList>
      )}
      {unplaced.length > 0 && (
        <CouldntCheck
          as="p"
          className="mx-3 mt-2 px-3 py-2 text-sm text-muted-foreground md:mx-0"
        >
          Couldn't check whether {names(unplaced)}{" "}
          {unplaced.length > 1 ? "are" : "is"} starting.
        </CouldntCheck>
      )}
    </section>
  );
}
