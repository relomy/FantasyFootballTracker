import { hueColor } from "@/lib/leagueMeta";
import { WaiverTag } from "./WaiverTag";

/** Small coloured dot identifying a league; decorative, always paired with text. */
export function LeagueDot({ hue }: { hue: number }) {
  return (
    <span
      aria-hidden="true"
      className="inline-block size-2 shrink-0 rounded-full"
      style={{ backgroundColor: hueColor(hue) }}
    />
  );
}

/** "Yours" in words, with a spoken equivalent, so it never rests on colour alone. */
function YoursMarker({ show }: { show?: boolean }) {
  if (!show) return null;
  return (
    <span className="rounded bg-primary/15 px-1 text-[10px] font-semibold uppercase text-primary">
      <span aria-hidden="true">Yours</span>
      <span className="sr-only">On your team</span>
    </span>
  );
}

/**
 * League abbreviation with its dot; `name` adds the full league name as a tooltip. `waivers`
 * marks an On waivers league with "W · {day}"; omit it for a free agent league. `mine` marks
 * a league where the player is on my Viewing-as team, in words (not colour alone).
 */
export function LeagueTag({
  code,
  hue,
  name,
  waivers,
  mine,
}: {
  code: string;
  hue: number;
  name?: string;
  waivers?: { clearsAt?: string };
  mine?: boolean;
}) {
  return (
    <span
      title={name}
      className="inline-flex items-center gap-1.5 rounded-md bg-muted px-1.5 py-0.5 text-[11px] font-semibold text-foreground"
    >
      <LeagueDot hue={hue} />
      {code}
      {waivers && (
        <WaiverTag clearsAt={waivers.clearsAt} className="text-attention" />
      )}
      <YoursMarker show={mine} />
    </span>
  );
}
