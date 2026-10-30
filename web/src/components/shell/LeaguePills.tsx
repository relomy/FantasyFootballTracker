import { useMemo } from "react";
import { NavLink } from "react-router-dom";
import { useLeaguesQuery } from "@/queries/leagues";
import { buildLeagueMeta, leagueKey } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import { LeagueDot } from "@/components/LeagueTag";
import { cn } from "@/lib/utils";
import { focusRing } from "./PrimaryNav";

/**
 * League switcher. The URL is the source of truth: NavLink derives the active row.
 * Mobile shows short league codes as chips; the sidebar shows full names + platform.
 */
export default function LeaguePills() {
  const { data, isError } = useLeaguesQuery();
  const leagues = useMemo(() => data ?? [], [data]);
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);

  if (isError) {
    return <p className="text-xs text-muted-foreground">Leagues unavailable</p>;
  }
  return (
    <nav aria-label="Leagues" className="min-w-0">
      <p className="mt-4 hidden px-3 pb-1 text-[11px] font-semibold uppercase tracking-[0.08em] text-muted-foreground md:block">
        Leagues
      </p>
      <ul className="-mx-1 flex gap-1 overflow-x-auto px-1 py-1 md:mx-0 md:flex-col md:overflow-visible md:px-0 md:py-0">
        {leagues.map((l) => {
          const key = leagueKey(l.provider, l.leagueId);
          return (
            <li key={key} className="shrink-0">
              <NavLink
                to={leaguePath(l)}
                title={l.name}
                className={({ isActive }) =>
                  cn(
                    "flex items-center gap-2 whitespace-nowrap rounded-lg px-3 py-1.5 text-sm",
                    focusRing,
                    isActive
                      ? "bg-muted font-medium text-foreground"
                      : "text-muted-foreground hover:text-foreground",
                  )
                }
              >
                <LeagueDot hue={meta[key].hue} />
                <span className="hidden min-w-0 flex-1 truncate md:inline">
                  {l.name}
                </span>
                <span className="md:hidden">{meta[key].code}</span>
                <span className="ml-auto hidden shrink-0 text-[10px] uppercase text-muted-foreground md:inline">
                  {l.provider}
                </span>
              </NavLink>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
