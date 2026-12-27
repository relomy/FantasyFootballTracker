import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";

const chip = (on: boolean) =>
  `min-h-11 min-w-9 rounded-full px-2.5 text-[14.5px] font-semibold ${
    on ? "bg-primary text-primary-foreground" : "text-muted-foreground"
  }`;

/** "All" plus one short-code chip per configured league; selection is a league key or null. */
export function LeagueChips({
  leagues,
  meta,
  selected,
  onSelect,
  failed,
}: {
  leagues: ConfiguredLeague[];
  meta: LeagueMetaMap;
  selected: string | null;
  onSelect: (key: string | null) => void;
  /** Keys of leagues that couldn't be read; their chips are dashed. */
  failed?: ReadonlySet<string>;
}) {
  return (
    <div role="group" aria-label="League" className="flex flex-wrap">
      <button
        type="button"
        aria-label="All leagues"
        aria-pressed={selected === null}
        className={chip(selected === null)}
        onClick={() => onSelect(null)}
      >
        All
      </button>
      {leagues.map((l) => {
        const key = leagueKey(l.provider, l.leagueId);
        const down = failed?.has(key);
        return (
          <button
            key={key}
            type="button"
            aria-label={down ? `${l.name}, couldn't check` : l.name}
            aria-pressed={selected === key}
            className={`${chip(selected === key)} ${down ? "border border-dashed border-unchecked" : ""}`}
            onClick={() => onSelect(key)}
            title={l.name}
          >
            {meta[key]?.code}
          </button>
        );
      })}
    </div>
  );
}
