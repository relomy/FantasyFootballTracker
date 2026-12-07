import { Link } from "react-router-dom";
import { SlotLabel } from "@/components/SlotLabel";
import { LeagueDot } from "@/components/LeagueTag";
import { WaiverTag } from "@/components/WaiverTag";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import { LEAGUE_STATE, textOf, type LeagueState } from "@/lib/ownershipStates";
import { cn } from "@/lib/utils";
import type { ConfiguredLeague } from "@/types/dtos";

const PILL = "rounded-full px-2.5 py-0.5 text-xs font-medium";

// What the row says: fixed text, or the waiver tag with its clear time.
function Shown({ s }: { s: LeagueState }) {
  const look = LEAGUE_STATE[s.state];
  return look.shows === "waivers" ? (
    <WaiverTag clearsAt={s.clearsAt} />
  ) : (
    textOf(s).row
  );
}

function OwnedBy({ s }: { s: LeagueState }) {
  return (
    <>
      <span className="flex items-baseline justify-end gap-1.5">
        <span className="truncate text-sm font-medium">
          {s.team ?? LEAGUE_STATE.owned.row}
        </span>
        <SlotLabel slot={s.slot} />
      </span>
      {s.owner && s.owner !== s.team && (
        <span className="block truncate text-xs text-muted-foreground">
          {s.owner}
        </span>
      )}
    </>
  );
}

function Status({ league, s }: { league: ConfiguredLeague; s: LeagueState }) {
  const look = LEAGUE_STATE[s.state];
  // A league where the player can be got links to it.
  if (look.available)
    return (
      <Link to={leaguePath(league)} className={cn(PILL, look.tone)}>
        <Shown s={s} />
      </Link>
    );
  if (look.shows === "team") return <OwnedBy s={s} />;
  if (look.pill)
    return (
      <span className={cn(PILL, look.tone)}>
        <Shown s={s} />
      </span>
    );
  return <span className="text-xs text-muted-foreground">{textOf(s).row}</span>;
}

/** One row per configured league: full name and code, and where the player stands there. */
export function LeagueRows({
  rows,
  meta,
  loading,
}: {
  rows: { league: ConfiguredLeague; state: LeagueState }[];
  meta: LeagueMetaMap;
  loading: boolean;
}) {
  return (
    <ul>
      {rows.map(({ league: l, state }) => {
        const m = meta[leagueKey(l.provider, l.leagueId)];
        return (
          <li
            key={leagueKey(l.provider, l.leagueId)}
            className="flex items-center gap-3 border-b border-border py-3 last:border-0"
          >
            <span className="flex min-w-0 flex-1 items-center gap-2.5">
              {m && <LeagueDot hue={m.hue} />}
              <span className="min-w-0">
                <span className="block truncate text-sm font-medium">
                  {l.name}
                </span>
                <span className="block text-xs text-muted-foreground">
                  {m?.code} · {l.provider}
                </span>
              </span>
            </span>
            <span className="min-w-0 max-w-[55%] text-right">
              {loading ? (
                <span className="inline-block h-5 w-24 animate-pulse rounded-md bg-muted" />
              ) : (
                <Status league={l} s={state} />
              )}
            </span>
          </li>
        );
      })}
    </ul>
  );
}
