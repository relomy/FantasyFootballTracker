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

/**
 * League abbreviation with its dot; `name` adds the full league name as a tooltip. `waivers`
 * marks an On waivers league with "W · {day}"; omit it for a free agent league.
 */
export function LeagueTag({
  code,
  hue,
  name,
  waivers,
}: {
  code: string;
  hue: number;
  name?: string;
  waivers?: { clearsAt?: string };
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
    </span>
  );
}
