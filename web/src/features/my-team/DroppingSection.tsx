import { CouldntCheck } from "@/components/CouldntCheck";
import { useState } from "react";
import { ExpertRanksText } from "@/features/player-details/ExpertRanksLine";
import { useExpertRanks } from "@/features/player-details/useExpertRanks";
import { teamCode } from "@/lib/format";
import { beingDropped, type Dropped } from "@/lib/lineupAttention";
import type { RosterPlayer } from "@/types/dtos";
import { CardList, PlayerCard } from "./PlayerCard";
import { ByeNote, Counts, InjuryNote } from "./PlayerMarks";
import { sectionHeading } from "./sectionHeading";
import type { SleeperCounts } from "./useSleeperCounts";

const SHOWN = 3;

/** Where a panel does rank them, or one couldn't be checked; otherwise there is no line. */
function StillRanked({ player }: { player: RosterPlayer }) {
  const read = useExpertRanks(player);
  const ranks = Object.values(read);
  const failed = ranks.some((r) => r.state === "unchecked");
  if (!failed && !ranks.some((r) => r.state === "ranked")) return null;
  return (
    <span className="block">
      {!failed && "Still ranked: "}
      <ExpertRanksText ranks={read} />
    </span>
  );
}

function DropCard({
  dropped: { player, drop },
  age,
}: {
  dropped: Dropped;
  age: number | null | undefined;
}) {
  return (
    <PlayerCard player={player} aside={<Counts counts={[drop]} />}>
      <span className="flex flex-wrap gap-x-1">
        <span>
          {player.position} {teamCode(player.nflTeam)}
          {age ? `, age ${age}` : ""}
        </span>
        <InjuryNote status={player.injuryStatus} />
        <ByeNote bye={player.byeThisWeek} />
      </span>
      <StillRanked player={player} />
    </PlayerCard>
  );
}

/** The team's players other Sleeper leagues are dropping, biggest first. */
export function DroppingSection({
  players,
  counts,
}: {
  players: RosterPlayer[];
  counts: SleeperCounts;
}) {
  const [all, setAll] = useState(false);
  if (counts.pending) return null;
  const dropped = beingDropped(players, counts.of);
  if (dropped.length === 0 && !counts.failed) return null;
  const shown = all ? dropped : dropped.slice(0, SHOWN);
  return (
    <section aria-labelledby="dropping-h" className="-mx-4 md:mx-0">
      <h2 id="dropping-h" className={`px-4 pb-2.5 md:px-0 ${sectionHeading}`}>
        Others are dropping
      </h2>
      {counts.failed && (
        <CouldntCheck
          as="p"
          className="mx-3 mb-2 px-3 py-2 text-sm text-muted-foreground md:mx-0"
        >
          Couldn't check everything others are dropping on Sleeper.
        </CouldntCheck>
      )}
      {shown.length > 0 && (
        <CardList label="Players being dropped">
          {shown.map((d) => (
            <DropCard
              key={d.player.playerId}
              dropped={d}
              age={counts.ageOf(d.player.playerId)}
            />
          ))}
        </CardList>
      )}
      {!all && dropped.length > SHOWN && (
        <button
          type="button"
          onClick={() => setAll(true)}
          className="mt-1 min-h-11 px-4 md:px-0 text-sm font-semibold text-foreground underline underline-offset-2"
        >
          Show all {dropped.length}
        </button>
      )}
    </section>
  );
}
