import { useState } from "react";
import { ChevronDown, ExternalLink } from "lucide-react";
import { LeagueDot } from "@/components/LeagueTag";
import { WaiverTag } from "@/components/WaiverTag";
import { ErrorState, LoadingState } from "@/features/market/LoadStates";
import { Notice } from "@/features/market/SignalNotices";
import { fullNameOf, panelOf } from "./expertPanels";
import { RosteredToggle } from "./RosteredToggle";
import { labelLeagues, type LabelledLeague } from "@/lib/leagueMeta";
import { LEAGUE_STATE, textOf, verdictState } from "@/lib/ownershipStates";
import { useLeaguesQuery } from "@/queries/leagues";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type {
  ExpertPanel,
  FaabRange,
  ReadyWaiverRanking,
  ReadyWaiverRanks,
  WaiverRankEntry,
  WaiverRanking,
  WaiverRanks,
} from "@/types/dtos";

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
  const entryLeague = entry.leagues.find(
    (l) => l.provider === league.provider && l.leagueId === league.leagueId,
  );
  const state = verdictState(league, entryLeague?.leagueAvailability);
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

function ExpertNote({ panel, note }: { panel: ExpertPanel; note: string }) {
  const [open, setOpen] = useState(false);
  return (
    <div className={columnOf(panel).indent}>
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className="mt-2 flex items-center gap-1 text-xs text-muted-foreground pointer-coarse:mt-4"
      >
        <ChevronDown
          size={14}
          className={`transition-transform ${open ? "" : "-rotate-90"}`}
        />
        Expert note
      </button>
      {open && (
        <p className="mt-1 text-xs leading-relaxed text-muted-foreground">
          {note}
        </p>
      )}
    </div>
  );
}

/** The Expert panel's page of a player; nothing when the panel has none. */
function PlayerLink({ panel, url }: { panel: ExpertPanel; url?: string }) {
  return url ? (
    <a
      href={url}
      target="_blank"
      rel="noreferrer"
      className="inline-flex items-center gap-1 text-xs text-primary hover:underline"
    >
      {fullNameOf(panel)}
      <ExternalLink aria-hidden="true" size={11} />
    </a>
  ) : null;
}

// The panel's own numbers, bare: no unit is stated anywhere. A 0–0 range reads "0" (bid nothing).
function faabText({ low, high }: FaabRange) {
  return low === 0 && high === 0 ? "0" : `${low}–${high}`;
}

// The rank column is one fixed width in a list, so names line up whether or not a row has a FAAB
// range. A panel that gives ranges gets a wider column, and the chips below indent to match.
const RANK_COLUMN = {
  narrow: { width: "w-10", indent: "pl-12" },
  wide: { width: "w-16", indent: "pl-[4.5rem]" },
};
const columnOf = (panel: ExpertPanel) =>
  RANK_COLUMN[panelOf(panel).faab ? "wide" : "narrow"];

// "RB3", with the panel's FAAB range under it when it gave one: "RB3" over "FAAB 0–10".
function RankLabel({
  panel,
  entry,
}: {
  panel: ExpertPanel;
  entry: WaiverRankEntry;
}) {
  return (
    <span
      className={`${columnOf(panel).width} shrink-0 text-xs font-semibold tabular-nums text-muted-foreground`}
    >
      {entry.waiverRank}
      {entry.faabRange && (
        <span className="block whitespace-nowrap text-[11px] font-normal">
          FAAB {faabText(entry.faabRange)}
        </span>
      )}
    </span>
  );
}

function Row({
  panel,
  entry,
  leagues,
  dim,
}: {
  panel: ExpertPanel;
  entry: WaiverRankEntry;
  leagues: LabelledLeague[];
  dim?: boolean;
}) {
  const { fullName, nflTeam } = entry.player ?? entry.unmatched;
  return (
    <li className={`px-4 py-3 ${dim ? "opacity-60" : ""}`}>
      <div className="flex items-baseline gap-2">
        <RankLabel panel={panel} entry={entry} />
        <span className="min-w-0 flex-1 truncate text-sm font-medium">
          {fullName}
        </span>
        {entry.unmatched && (
          <span className="shrink-0 text-[11px] text-muted-foreground">
            not matched
          </span>
        )}
        <span className="text-xs text-muted-foreground">{nflTeam}</span>
        <PlayerLink panel={panel} url={entry.playerPageUrl} />
      </div>
      <ul
        aria-label={`${fullName} by league`}
        className={`mt-2 flex flex-wrap gap-1.5 ${columnOf(panel).indent}`}
      >
        {leagues.map((l) => (
          <LeagueChip key={l.key} entry={entry} labelled={l} />
        ))}
      </ul>
      {entry.expertNote && <ExpertNote panel={panel} note={entry.expertNote} />}
    </li>
  );
}

function Rows({
  panel,
  entries,
  leagues,
  dim,
}: {
  panel: ExpertPanel;
  entries: WaiverRankEntry[];
  leagues: LabelledLeague[];
  dim?: boolean;
}) {
  return (
    <ol className="mt-2 divide-y divide-border overflow-hidden rounded-xl border border-border bg-card">
      {entries.map((e) => (
        <Row
          key={e.waiverRank}
          panel={panel}
          entry={e}
          leagues={leagues}
          dim={dim}
        />
      ))}
    </ol>
  );
}

const sectionId = (position: string) => `waiver-ranks-${position}`;

function CapNote({
  panel,
  shown,
  total,
}: {
  panel: ExpertPanel;
  shown: number;
  total: number;
}) {
  return panelOf(panel).capped && total > shown ? (
    <p className="text-xs text-muted-foreground">
      Top {shown} of {total}
    </p>
  ) : null;
}

function RankedPlayers({
  panel,
  ranking: { position, isStale, totalRanked, entries },
  leagues,
}: {
  panel: ExpertPanel;
  ranking: ReadyWaiverRanking;
  leagues: LabelledLeague[];
}) {
  const rostered = entries.filter((e) => e.ownershipHeadline === "owned");
  const listed = entries.filter((e) => e.ownershipHeadline !== "owned");
  return (
    <>
      {isStale && (
        <p className="text-xs text-attention">
          Stale: the latest {position} refresh failed.
        </p>
      )}
      <CapNote panel={panel} shown={entries.length} total={totalRanked} />
      {listed.length === 0 ? (
        <p className="mt-2 text-sm text-muted-foreground">
          Every {position} waiver rank shown is rostered in every league.
        </p>
      ) : (
        <Rows panel={panel} entries={listed} leagues={leagues} />
      )}
      <RosteredToggle scope="every league" count={rostered.length}>
        <Rows panel={panel} entries={rostered} leagues={leagues} dim />
      </RosteredToggle>
    </>
  );
}

type NoRanks = {
  state: Exclude<WaiverRanks["state"], "ready">;
  week?: number;
  position?: string;
  panel?: ExpertPanel;
};

// Why there are no ranks: at one position, or in the whole view when none is named.
const NO_RANKS_MESSAGES: Record<NoRanks["state"], (about: NoRanks) => string> =
  {
    notConfigured: () =>
      "Waiver ranks are not configured. Set FantasyPros:ApiKey to turn them on.",
    notPublished: ({ week, position }) =>
      `Week ${week} ${position ? `${position} ` : ""}rankings aren't out yet`,
    offseason: () => "No waiver ranks until the season starts",
    unavailable: ({ position }) =>
      `${position ? `${position} waiver` : "Waiver"} ranks unavailable right now`,
  };

// Only a panel with a key can be not configured; for any other it can't be told why, so it is
// unavailable rather than a message blaming FantasyPros.
const noRanksMessage = (about: NoRanks) =>
  NO_RANKS_MESSAGES[
    about.state === "notConfigured" &&
    !(about.panel && panelOf(about.panel).needsKey)
      ? "unavailable"
      : about.state
  ](about);

function Ranking({
  panel,
  ranking,
  week,
  leagues,
}: {
  panel: ExpertPanel;
  ranking: WaiverRanking;
  week: number;
  leagues: LabelledLeague[];
}) {
  const { position } = ranking;
  return (
    <section
      id={sectionId(position)}
      aria-label={position}
      className="mt-5 scroll-mt-16"
    >
      <h2 className="text-sm font-semibold">{position}</h2>
      {ranking.state === "ready" ? (
        <RankedPlayers panel={panel} ranking={ranking} leagues={leagues} />
      ) : (
        <p className="mt-2 text-sm text-muted-foreground">
          {noRanksMessage({ ...ranking, week })}
        </p>
      )}
    </section>
  );
}

/** Stays at the top of the screen while the one long list scrolls under it. */
function JumpBar({ positions }: { positions: string[] }) {
  return (
    <nav
      aria-label="Position"
      className="sticky top-0 z-10 -mx-4 mt-4 flex gap-1 border-b border-border bg-background/95 px-4 py-2 backdrop-blur pointer-coarse:py-3"
    >
      {positions.map((position) => (
        <button
          key={position}
          type="button"
          onClick={() =>
            document
              .getElementById(sectionId(position))
              ?.scrollIntoView({ block: "start" })
          }
          className="min-w-11 rounded-full px-3 py-1 text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-accent-foreground"
        >
          {position}
        </button>
      ))}
    </nav>
  );
}

/** The line under Market's title; names the week once the ranks are in. */
export function WaiverRanksSubtitle({ panel }: { panel: ExpertPanel }) {
  const { data } = useWaiverRanks(panel);
  const week = data && "week" in data ? data.week : undefined;
  const subject = week === undefined ? "Waiver" : `Week ${week} waiver`;
  return (
    <p className="mt-1 text-sm text-muted-foreground">
      {`${subject} ranks from ${fullNameOf(panel)}, seen through your leagues.`}
    </p>
  );
}

const lastUpdated = (utc: string) =>
  new Date(utc).toLocaleString("en-US", {
    weekday: "short",
    month: "short",
    day: "numeric",
    hour: "2-digit",
    hourCycle: "h23",
    minute: "2-digit",
  });

const LoadError = () => (
  <ErrorState message="Could not load waiver ranks. Please try again." />
);
const Loading = () => <LoadingState label="Loading waiver ranks…" />;

function ReadyView({ ranks }: { ranks: ReadyWaiverRanks }) {
  const leagues = useLeaguesQuery();
  if (leagues.isError) return <LoadError />;
  if (leagues.isPending) return <Loading />;
  const labelled = labelLeagues(leagues.data);
  const stale = ranks.positions
    .filter((r) => r.state === "ready" && r.isStale)
    .map((r) => r.position);
  return (
    <>
      {ranks.isStale && ranks.lastUpdatedUtc && (
        <Notice
          message={`The latest refresh failed for ${stale.join(", ")}. The oldest waiver ranks shown were last updated ${lastUpdated(ranks.lastUpdatedUtc)}.`}
          warn
        />
      )}
      <JumpBar positions={ranks.positions.map((r) => r.position)} />
      {ranks.positions.map((ranking) => (
        <Ranking
          key={ranking.position}
          panel={ranks.panel}
          ranking={ranking}
          week={ranks.week}
          leagues={labelled}
        />
      ))}
    </>
  );
}

/** One Expert panel's Waiver rankings for this week, position by position, with each configured league's League availability. */
export function WaiverRanksView({ panel }: { panel: ExpertPanel }) {
  const ranks = useWaiverRanks(panel);
  if (ranks.isError) return <LoadError />;
  if (ranks.isPending) return <Loading />;
  if (ranks.data.state !== "ready")
    return (
      <p className="mt-6 rounded-xl border border-border bg-card p-4 text-sm text-muted-foreground">
        {noRanksMessage(ranks.data)}
      </p>
    );
  return <ReadyView ranks={ranks.data} />;
}
