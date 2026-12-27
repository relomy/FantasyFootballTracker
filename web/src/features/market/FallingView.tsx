import { Fragment } from "react";
import { Link } from "react-router-dom";
import { leaguePath } from "@/lib/leaguePrefs";
import type { LabelledLeague } from "@/lib/leagueMeta";
import { waiverLabel } from "@/lib/waivers";
import { CompactRows, type Note } from "./CompactRows";
import { PlayerRows, type PlayerRow } from "@/features/player-rows/PlayerRows";
import { LoadingState } from "@/components/LoadStates";
import { Empty, Section } from "./Section";
import {
  largestCount,
  trendingRows,
  unchecked,
} from "@/features/player-rows/trendingRows";
import { gapNotes, type TrendingViewProps } from "./trendingLeagues";

const yours = ({ leagues }: PlayerRow) =>
  leagues.some((l) => l.state?.state === "mine");

function openNotes({ leagues }: PlayerRow): Note[] {
  const free = leagues.filter((l) => l.state?.state === "freeAgent");
  const waiting = leagues.flatMap((l): Note[] => {
    if (l.state?.state !== "waivers") return [];
    const at = l.state.clearsAt;
    const day = (at && waiverLabel(at).day) || "waivers";
    return [{ text: `${l.meta.code} ${day}`, tone: "wait" }];
  });
  const now: Note[] = free.length
    ? [
        {
          text: `Open in ${free.map((l) => l.meta.code).join(", ")}`,
          tone: "open",
        },
      ]
    : [];
  return [...now, ...waiting];
}

function notesFor(row: PlayerRow): Note[] {
  return [...openNotes(row), ...gapNotes(row.leagues)];
}

/** Leagues with no Viewing-as team, whose players can't be told apart from anyone's. */
function PickTeam({ leagues }: { leagues: LabelledLeague[] }) {
  if (leagues.length === 0) return null;
  const names = new Intl.ListFormat("en-US").formatToParts(
    leagues.map((l) => l.league.name),
  );
  return (
    <p className="mx-4 mb-3 rounded-md border border-dashed border-unchecked p-3 text-sm text-muted-foreground">
      Pick your team in{" "}
      {names.map((part, i) => {
        const league = leagues.find(
          (l) => part.type === "element" && l.league.name === part.value,
        )?.league;
        return (
          // oxlint-disable-next-line react/no-array-index-key -- a fixed list of words
          <Fragment key={i}>
            {league ? (
              <Link to={leaguePath(league)} className="underline">
                {part.value}
              </Link>
            ) : (
              part.value
            )}
          </Fragment>
        );
      })}{" "}
      to see which of these are yours.
    </p>
  );
}

function NoneYours({ rows, limit }: { rows: PlayerRow[]; limit: number }) {
  const gaps = rows.some((r) => r.leagues.some(unchecked));
  return (
    <Empty>
      {gaps
        ? "Couldn't check every league, so some of these may be yours."
        : `None of your players are in Sleeper's ${limit} most dropped.`}
    </Empty>
  );
}

/** Trending drops: your players as heat rows, everyone else compactly. */
export function FallingView(
  props: TrendingViewProps & {
    /** Leagues in view where no team is Viewing-as. */
    noTeam: LabelledLeague[];
  },
) {
  const { section, leagues, noTeam } = props;
  const rows = trendingRows(section, leagues, props.standingOf);
  // A player could move between the lists until every roster is read.
  if (rows.some((r) => r.leagues.some((l) => !l.state)))
    return <LoadingState label="Checking your teams…" />;
  const mine = rows.filter(yours);
  const rest = rows
    .filter((r) => !yours(r))
    .map((r) => ({ player: r.player, count: r.count, notes: notesFor(r) }));
  return (
    <>
      <Section title="On your teams" bleed>
        <PickTeam leagues={noTeam} />
        {mine.length > 0 && (
          <PlayerRows
            rows={mine}
            heat={{ direction: "drop", max: largestCount(section) }}
            chips="yours"
          />
        )}
        {mine.length === 0 && noTeam.length < leagues.length && (
          <NoneYours rows={rows} limit={section.limit} />
        )}
      </Section>
      {rest.length > 0 && (
        <Section title="Everyone else falling">
          <CompactRows rows={rest} direction="drop" />
        </Section>
      )}
    </>
  );
}
