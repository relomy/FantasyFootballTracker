import { hueColor } from "@/lib/leagueMeta";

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

/** League abbreviation with its dot; `name` adds the full league name as a tooltip. */
export function LeagueTag({
  code,
  hue,
  name,
}: {
  code: string;
  hue: number;
  name?: string;
}) {
  return (
    <span
      title={name}
      className="inline-flex items-center gap-1.5 rounded-md bg-muted px-1.5 py-0.5 text-[11px] font-semibold text-foreground"
    >
      <LeagueDot hue={hue} />
      {code}
    </span>
  );
}
