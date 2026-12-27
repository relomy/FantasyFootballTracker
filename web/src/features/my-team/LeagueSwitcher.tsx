import { useMemo } from "react";
import { NavLink } from "react-router-dom";
import { useLeaguesQuery } from "@/queries/leagues";
import { labelLeagues } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import { cn } from "@/lib/utils";

/** League chips: the URL is the source of truth, so NavLink derives the current one. */
export default function LeagueSwitcher() {
  const { data, isError } = useLeaguesQuery();
  const labelled = useMemo(() => labelLeagues(data ?? []), [data]);

  if (isError) {
    return <p className="text-sm text-muted-foreground">Leagues unavailable</p>;
  }
  return (
    <nav aria-label="Leagues" className="min-w-0">
      {/* Each chip is 44px both ways, so the scroller clips no touch area; the padding
          makes room for the focus ring. */}
      <ul className="-m-1 flex gap-1.5 overflow-x-auto p-1">
        {labelled.map(({ league, key, meta }) => (
          <li key={key} className="shrink-0">
            <NavLink
              to={leaguePath(league)}
              aria-label={league.name}
              title={league.name}
              className={({ isActive }) =>
                cn(
                  "flex h-11 min-w-11 items-center justify-center whitespace-nowrap rounded-full px-2.5 text-[0.9375rem] font-semibold",
                  isActive
                    ? "bg-primary text-primary-foreground"
                    : "text-muted-foreground hover:text-foreground",
                )
              }
            >
              {meta.code}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
