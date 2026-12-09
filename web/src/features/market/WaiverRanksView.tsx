import { AlertTriangle, ExternalLink } from "lucide-react";
import { LeagueDot } from "@/components/LeagueTag";
import { WaiverTag } from "@/components/WaiverTag";
import { Skeleton } from "@/components/ui/skeleton";
import { labelLeagues, type LabelledLeague } from "@/lib/leagueMeta";
import { LEAGUE_STATE, textOf, verdictState } from "@/lib/ownershipStates";
import { useLeaguesQuery } from "@/queries/leagues";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { WaiverRankEntry, WaiverRanking } from "@/types/dtos";

const MUTED_CHIP = "border-border bg-muted/50 text-muted-foreground";
// Only a league where the player can be got is tinted; every other state is muted.
const CHIP_TONES: Partial<Record<keyof typeof LEAGUE_STATE, string>> = {
  freeAgent: "border-positive/40 bg-positive/10 text-foreground",
  waivers: "border-attention/40 bg-attention/10 text-foreground",
};

function LeagueChip({
  entry,
  labelled: { league, meta },
}: {
  entry: WaiverRankEntry;
  labelled: LabelledLeague;
}) {
  const sent = entry.leagues.find(
    (l) => l.provider === league.provider && l.leagueId === league.leagueId,
  );
  const state = verdictState(league, sent?.leagueAvailability);
  return (
    <li
      title={`${league.name}: ${textOf(state).row}`}
      className={`inline-flex items-center gap-1 whitespace-nowrap rounded-md border px-1.5 py-1 text-[11px] ${CHIP_TONES[state.state] ?? MUTED_CHIP}`}
    >
      <LeagueDot hue={meta.hue} />
      <span className="font-semibold">{meta.code}</span>
      {state.state === "waivers" ? (
        <WaiverTag clearsAt={state.clearsAt} className="text-attention" />
      ) : (
        <span className={state.state === "freeAgent" ? "text-positive" : ""}>
          {LEAGUE_STATE[state.state].row}
        </span>
      )}
    </li>
  );
}

function Row({
  entry,
  leagues,
}: {
  entry: WaiverRankEntry;
  leagues: LabelledLeague[];
}) {
  const { fullName, nflTeam } = entry.player ?? entry.unmatched;
  return (
    <li className="px-4 py-3">
      <div className="flex items-center gap-2">
        <span className="w-9 shrink-0 text-xs font-semibold tabular-nums text-muted-foreground">
          {entry.waiverRank}
        </span>
        <span className="min-w-0 flex-1 truncate text-sm font-medium">
          {fullName}
        </span>
        {entry.unmatched && (
          <span className="shrink-0 text-[11px] text-muted-foreground">
            not matched
          </span>
        )}
        <span className="text-xs text-muted-foreground">{nflTeam}</span>
        <a
          href={entry.playerPageUrl}
          target="_blank"
          rel="noreferrer"
          className="inline-flex items-center gap-1 text-xs text-primary hover:underline"
        >
          FantasyPros
          <ExternalLink aria-hidden="true" size={11} />
        </a>
      </div>
      <ul
        aria-label={`${fullName} by league`}
        className="mt-2 flex flex-wrap gap-1.5 pl-11"
      >
        {leagues.map((l) => (
          <LeagueChip key={l.key} entry={entry} labelled={l} />
        ))}
      </ul>
    </li>
  );
}

function Ranking({
  ranking: { position, entries },
  week,
  leagues,
}: {
  ranking: WaiverRanking;
  week: number;
  leagues: LabelledLeague[];
}) {
  return (
    <section aria-label={position} className="mt-5">
      <h2 className="text-sm font-semibold">{position}</h2>
      {entries.length === 0 ? (
        <p className="mt-2 text-sm text-muted-foreground">
          No {position} waiver ranks to show for week {week}.
        </p>
      ) : (
        <ol className="mt-2 divide-y divide-border overflow-hidden rounded-xl border border-border bg-card">
          {entries.map((e) => (
            <Row
              key={e.player?.playerId ?? e.playerPageUrl}
              entry={e}
              leagues={leagues}
            />
          ))}
        </ol>
      )}
    </section>
  );
}

/** The line under Market's title; names the week once the ranks are in. */
export function WaiverRanksSubtitle() {
  const week = useWaiverRanks().data?.week;
  const subject = week === undefined ? "Waiver" : `Week ${week} waiver`;
  return (
    <p className="mt-1 text-sm text-muted-foreground">
      {`${subject} ranks from FantasyPros experts, seen through your leagues.`}
    </p>
  );
}

/** This week's Waiver ranking with each configured league's League availability. */
export function WaiverRanksView() {
  const ranks = useWaiverRanks();
  const leagues = useLeaguesQuery();
  if (ranks.isError || leagues.isError)
    return (
      <p
        role="alert"
        className="mt-6 flex items-center gap-2 rounded-md border border-destructive/50 bg-destructive/10 p-4 text-sm text-destructive"
      >
        <AlertTriangle className="h-4 w-4" />
        Could not load waiver ranks. Please try again.
      </p>
    );
  if (ranks.isPending || leagues.isPending)
    return (
      <div role="status" aria-live="polite" className="mt-6 space-y-2">
        <span className="sr-only">Loading waiver ranks…</span>
        {[0, 1, 2, 3].map((i) => (
          <Skeleton key={i} className="h-14 w-full rounded-lg" />
        ))}
      </div>
    );
  const labelled = labelLeagues(leagues.data);
  return ranks.data.positions.map((ranking) => (
    <Ranking
      key={ranking.position}
      ranking={ranking}
      week={ranks.data.week}
      leagues={labelled}
    />
  ));
}
