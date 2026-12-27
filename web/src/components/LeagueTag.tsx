import { WaiverTag } from "./WaiverTag";

/** "Yours" in words, with a spoken equivalent, so it never rests on colour alone. */
function YoursMarker({ show }: { show?: boolean }) {
  if (!show) return null;
  return (
    <span className="rounded bg-yours-cell px-1 font-semibold uppercase text-yours-cell-foreground">
      <span aria-hidden="true">Yours</span>
      <span className="sr-only">Yours: on your team</span>
    </span>
  );
}

/**
 * League abbreviation; `name` adds the full league name as a tooltip. `waivers`
 * marks an On waivers league with "W · {day}"; omit it for a free agent league. `mine` marks
 * a league where the player is on my Viewing-as team, in words (not colour alone).
 */
export function LeagueTag({
  code,
  name,
  waivers,
  mine,
}: {
  code: string;
  name?: string;
  waivers?: { clearsAt?: string };
  mine?: boolean;
}) {
  return (
    <span
      title={name}
      className="inline-flex items-center gap-1.5 rounded-md bg-muted px-1.5 py-0.5 text-[11px] font-semibold text-foreground"
    >
      {code}
      {waivers && (
        <WaiverTag clearsAt={waivers.clearsAt} className="text-wait" />
      )}
      <YoursMarker show={mine} />
    </span>
  );
}
