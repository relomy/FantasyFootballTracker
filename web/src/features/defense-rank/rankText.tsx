// What a Defense rank says, in words shared by This week and the player details.
import { ordinal } from "@/lib/format";
import { matchupEase } from "@/lib/matchupEase";
import { cn } from "@/lib/utils";
import type { OpponentDefense } from "@/types/dtos";

const EASE_TONE = { Easy: "text-add-now", Tough: "text-heading" };

// How the points sentence names who they were scored by.
const SCORERS: Record<string, string> = {
  K: "kickers",
  DEF: "defenses",
  DST: "defenses",
};

/** " · Easy" or " · Tough", and nothing for a middling rank. */
export function Ease({ rank }: { rank: number }) {
  const ease = matchupEase(rank);
  if (!ease) return null;
  return (
    <>
      {" · "}
      <span className={cn("font-semibold", EASE_TONE[ease])}>{ease}</span>
    </>
  );
}

/** The points allowed to the position and the rank; `subject` names the defense first. */
export function RankSentence({
  position,
  defense: { rank, pointsAllowed },
  subject,
}: {
  position: string;
  defense: OpponentDefense;
  subject?: string;
}) {
  const scorers = SCORERS[position] ?? `${position}s`;
  const says =
    pointsAllowed == null
      ? `against ${scorers}`
      : `allows ${pointsAllowed.toFixed(1)} points a game to ${scorers}`;
  return (
    <>
      {subject
        ? `${subject} ${says}: `
        : `${says.charAt(0).toUpperCase()}${says.slice(1)}: `}
      <span className="whitespace-nowrap">{ordinal(rank)} of 32.</span>
    </>
  );
}

/** The average across defenses, with its trailing space; nothing without the number. */
export function AverageAllowed({
  defense: { averagePointsAllowed },
}: {
  defense: OpponentDefense;
}) {
  return averagePointsAllowed == null
    ? null
    : `The average defense allows ${averagePointsAllowed.toFixed(1)}. `;
}
