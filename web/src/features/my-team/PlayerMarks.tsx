// What is written beside a player's name on "Your team": injury, bye and Sleeper counts.
import { Fragment } from "react";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { compact } from "@/lib/format";
import { injuryOf } from "@/lib/injury";
import { INJURY_REASON_LABEL } from "@/lib/injuryReasons";
import type { SleeperCount } from "@/lib/sleeperCounts";
import { cn } from "@/lib/utils";
import type { RosterPlayer } from "@/types/dtos";

// The short words a lineup is read in; codes not listed are read as they are.
const INJURY_WORD: Record<string, string> = {
  Q: "Questionable",
  D: "Doubtful",
  O: "Out",
  SUS: "Suspended",
  COV: "COVID",
};

const TONE = { warn: "text-wait", serious: "text-cant-play" } as const;

/** A dashed note for a value that couldn't be checked, never to be read as "none". */
function NotKnown({ noun, reason }: { noun: string; reason: string }) {
  const label = `${noun} couldn't be checked: ${reason}`;
  return (
    <span
      title={label}
      className="inline-block rounded border border-dashed border-unchecked px-1 text-muted-foreground"
    >
      <span aria-hidden="true">{noun} not known</span>
      <span className="sr-only">{label}</span>
    </span>
  );
}

type Status = RosterPlayer["injuryStatus"];

/** The injury a status reports; null when none, or when it couldn't be checked. */
function reportedInjury(status: Status) {
  if (typeof status !== "object" || !status) return injuryOf(status);
  return status.state === "known" ? injuryOf(status.value) : null;
}

function KnownInjury({ status, parens }: { status: Status; parens: boolean }) {
  const injury = reportedInjury(status);
  if (!injury) return null;
  const word = INJURY_WORD[injury.code] ?? injury.code;
  return (
    <span
      title={injury.label}
      className={parens ? undefined : TONE[injury.severity]}
    >
      {parens ? `(${word})` : word}
    </span>
  );
}

export function InjuryNote({
  status,
  parens = false,
}: {
  status: Status;
  /** As on a bench line: "(Out)". */
  parens?: boolean;
}) {
  return typeof status === "object" && status?.state === "unknown" ? (
    <NotKnown noun="Injury" reason={INJURY_REASON_LABEL[status.reason]} />
  ) : (
    <KnownInjury status={status} parens={parens} />
  );
}

export function ByeNote({ bye }: { bye: RosterPlayer["byeThisWeek"] }) {
  if (bye?.state === "unknown") {
    return <NotKnown noun="Bye" reason={BYE_REASON_LABEL[bye.reason]} />;
  }
  return bye?.value ? <span className="text-wait">Bye</span> : null;
}

const COUNT = {
  add: { sign: "+", tone: "text-being-added", words: "adds" },
  drop: { sign: "−", tone: "text-being-dropped", words: "drops" },
} as const;

export function Counts({ counts }: { counts: SleeperCount[] }) {
  return counts.map(({ kind, count, week }, i) => {
    const { sign, tone, words } = COUNT[kind];
    const text = `${sign}${compact(count)}${week ? " wk" : ""}`;
    return (
      <Fragment key={kind}>
        {i > 0 && " "}
        <span className={cn("whitespace-nowrap font-semibold", tone)}>
          <span aria-hidden="true">{text}</span>
          <span className="sr-only">
            {compact(count)} Sleeper {words} in {week ? "7 days" : "24 hours"}
          </span>
        </span>
      </Fragment>
    );
  });
}
