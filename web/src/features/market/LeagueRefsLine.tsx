import { LeagueTag } from "@/components/LeagueTag";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";

type LeagueRef = { provider: string; leagueId: string; leagueName: string };

/** A labelled line of league tags; `tagProps` adds per-league marks (waivers, Yours). */
export function LeagueRefsLine<T extends LeagueRef>({
  label,
  refs,
  meta,
  tagProps,
}: {
  label: string;
  refs: T[];
  meta: LeagueMetaMap;
  tagProps: (ref: T) => { waivers?: { clearsAt?: string }; mine?: boolean };
}) {
  if (refs.length === 0) return null;
  return (
    <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
      <span className="text-[11px] text-muted-foreground">{label}</span>
      {refs.map((l) => {
        const m = meta[leagueKey(l.provider, l.leagueId)];
        return m ? (
          <LeagueTag
            key={`${l.provider}:${l.leagueId}`}
            code={m.code}
            hue={m.hue}
            name={l.leagueName}
            {...tagProps(l)}
          />
        ) : null;
      })}
    </div>
  );
}
