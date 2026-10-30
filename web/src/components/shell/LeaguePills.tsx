import { useMemo } from "react";
import { NavLink } from "react-router-dom";
import { useLeaguesQuery } from "@/queries/leagues";
import { buildLeagueMeta, leagueKey } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import { LeagueDot } from "@/components/LeagueTag";
import { cn } from "@/lib/utils";
import { focusRing } from "./PrimaryNav";

/** League switcher. The URL is the source of truth: NavLink derives the active pill. */
export default function LeaguePills() {
  const { data, isError } = useLeaguesQuery();
  const leagues = useMemo(() => data ?? [], [data]);
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);

  if (isError) {
    return <p className="text-xs text-muted-foreground">Leagues unavailable</p>;
  }
  return (
    <nav aria-label="Leagues">
      <ul className="-mx-1 flex gap-2 overflow-x-auto px-1 py-1 md:flex-col md:overflow-visible">
        {leagues.map((l) => {
          const key = leagueKey(l.provider, l.leagueId);
          return (
            <li key={key} className="shrink-0">
              <NavLink
                to={leaguePath(l)}
                title={l.name}
                className={({ isActive }) =>
                  cn(
                    "flex items-center gap-2 rounded-full border px-3 py-1 text-sm",
                    focusRing,
                    isActive
                      ? "border-primary bg-accent text-foreground"
                      : "border-border text-muted-foreground hover:text-foreground",
                  )
                }
              >
                <LeagueDot hue={meta[key].hue} />
                <span className="whitespace-nowrap">{l.name}</span>
              </NavLink>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
