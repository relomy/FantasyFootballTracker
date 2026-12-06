import { LeagueDot } from "@/components/LeagueTag";
import { WaiverTag } from "@/components/WaiverTag";
import type { LeagueMeta } from "@/lib/leagueMeta";
import { LEAGUE_STATE, textOf, type LeagueState } from "@/lib/ownershipStates";
import { compact } from "@/lib/format";

function label(s: LeagueState) {
  const look = LEAGUE_STATE[s.state];
  if (look.shows === "waivers") return <WaiverTag clearsAt={s.clearsAt} />;
  if (look.shows === "team") return s.team ?? look.chip;
  return <FixedText s={s} />;
}

// The state's chip text; a named Unknown reason also gives its full text for hover and screen readers.
function FixedText({ s }: { s: LeagueState }) {
  const { chip, row } = textOf(s);
  if (chip === LEAGUE_STATE[s.state].chip) return chip;
  return (
    <span title={row}>
      <span aria-hidden="true">{chip}</span>
      <span className="sr-only">{row}</span>
    </span>
  );
}

/** One league's state for a player: coloured league code plus free agent / waivers / team / you. */
export function StateChip({
  meta,
  state,
}: {
  meta: LeagueMeta;
  state: LeagueState;
}) {
  return (
    <span
      className={`inline-flex max-w-full items-center gap-1.5 rounded-md py-0.5 pl-1.5 pr-2 text-[11px] ${LEAGUE_STATE[state.state].tone}`}
    >
      <LeagueDot hue={meta.hue} />
      <b className="font-semibold">{meta.code}</b>
      <span className="truncate">{label(state)}</span>
    </span>
  );
}

export type Delta = { count: number; dir: "add" | "drop" };

/** Trending add/drop count; the 24h window is stated in the tooltip. */
export function DeltaTag({ delta }: { delta?: Delta }) {
  if (!delta) return null;
  const add = delta.dir === "add";
  return (
    <span
      title="Sleeper adds/drops, last 24h"
      className={`font-mono text-xs font-semibold ${add ? "text-positive" : "text-negative"}`}
    >
      {add ? "+" : "−"}
      {compact(delta.count)}
    </span>
  );
}
