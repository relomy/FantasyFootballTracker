import { Link } from "react-router-dom";
import { LeagueDot } from "@/components/LeagueTag";
import { WaiverTag } from "@/components/WaiverTag";
import { leagueKey, type LeagueMetaMap } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import type { LeagueState } from "@/lib/ownershipStates";
import type { ConfiguredLeague } from "@/types/dtos";

const PILL = "rounded-full px-2.5 py-0.5 text-xs font-medium";

// A link to the league for a player who can be got there: a free agent or on waivers.
function AvailableLink({
  league,
  s,
}: {
  league: ConfiguredLeague;
  s: LeagueState;
}) {
  const waivers = s.state === "waivers";
  return (
    <Link
      to={leaguePath(league)}
      className={`${PILL} ${waivers ? "bg-attention/15 text-attention" : "bg-positive/15 text-positive"}`}
    >
      {waivers ? <WaiverTag clearsAt={s.clearsAt} /> : "Free agent"}
    </Link>
  );
}

function OwnedBy({ s }: { s: LeagueState }) {
  return (
    <>
      <span className="block truncate text-sm font-medium">{s.team}</span>
      {s.owner && s.owner !== s.team && (
        <span className="block truncate text-xs text-muted-foreground">
          {s.owner}
        </span>
      )}
    </>
  );
}

function Status({ league, s }: { league: ConfiguredLeague; s: LeagueState }) {
  if (s.state === "freeAgent" || s.state === "waivers")
    return <AvailableLink league={league} s={s} />;
  if (s.state === "mine")
    return (
      <span className={`${PILL} bg-primary/15 text-primary`}>
        On your roster
      </span>
    );
  if (s.state === "owned") return <OwnedBy s={s} />;
  return (
    <span className="text-xs text-muted-foreground">
      {s.state === "noSlot" ? "No roster slot" : "Unknown"}
    </span>
  );
}

/** One row per configured league: full name and code, and where the player stands there. */
export function LeagueRows({
  leagues,
  states,
  meta,
  loading,
}: {
  leagues: ConfiguredLeague[];
  states: LeagueState[];
  meta: LeagueMetaMap;
  loading: boolean;
}) {
  return (
    <ul>
      {leagues.map((l, i) => {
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
                <Status league={l} s={states[i]} />
              )}
            </span>
          </li>
        );
      })}
    </ul>
  );
}
