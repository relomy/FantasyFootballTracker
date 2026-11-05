import { LeagueDot } from "@/components/LeagueTag";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";

const chip = (on: boolean) =>
  `inline-flex items-center gap-2 rounded-full px-3 py-1.5 text-sm ${
    on
      ? "bg-primary text-primary-foreground"
      : "border border-border bg-card text-muted-foreground"
  }`;

/** "All leagues" plus one chip per configured league; selection is a league key or null. */
export function LeagueChips({
  leagues,
  meta,
  selected,
  onSelect,
}: {
  leagues: ConfiguredLeague[];
  meta: LeagueMetaMap;
  selected: string | null;
  onSelect: (key: string | null) => void;
}) {
  return (
    <div className="mt-6 flex flex-wrap gap-2">
      <button
        type="button"
        className={chip(selected === null)}
        onClick={() => onSelect(null)}
      >
        All leagues
      </button>
      {leagues.map((l) => {
        const key = leagueKey(l.provider, l.leagueId);
        const m = meta[key];
        return (
          <button
            key={key}
            type="button"
            className={chip(selected === key)}
            onClick={() => onSelect(key)}
            title={l.name}
          >
            {m && <LeagueDot hue={m.hue} />}
            <span className="md:hidden">{m?.code}</span>
            <span className="hidden md:inline">{l.name}</span>
          </button>
        );
      })}
    </div>
  );
}
