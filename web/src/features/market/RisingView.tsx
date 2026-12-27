import { CompactRows, type Note } from "./CompactRows";
import { PlayerRows, type PlayerRow } from "@/features/player-rows/PlayerRows";
import { Empty, Section } from "./Section";
import {
  largestCount,
  openToYou,
  trendingRows,
} from "@/features/player-rows/trendingRows";
import { gapNotes, type TrendingViewProps } from "./trendingLeagues";

function notesFor({ leagues }: PlayerRow): Note[] {
  const mine = leagues.filter((l) => l.state?.state === "mine");
  const yours: Note[] = mine.length
    ? [
        {
          text: `Yours in ${mine.map((l) => l.meta.code).join(", ")}`,
          tone: "yours",
        },
      ]
    : [];
  return [...yours, ...gapNotes(leagues)];
}

/** Trending adds: those you could add as heat rows, the rest compactly. */
export function RisingView(props: TrendingViewProps & { where: string }) {
  const { section, where } = props;
  const rows = trendingRows(section, props.leagues, props.standingOf);
  const could = rows.filter(openToYou);
  const rest = rows
    .filter((r) => !openToYou(r))
    .map((r) => ({ player: r.player, count: r.count, notes: notesFor(r) }));
  const gaps = rows.some((r) =>
    r.leagues.some((l) => l.state?.state === "unknown"),
  );
  return (
    <>
      <Section title="You could add" bleed>
        {could.length > 0 ? (
          <PlayerRows
            rows={could}
            heat={{ direction: "add", max: largestCount(section) }}
            chips="open"
          />
        ) : (
          <Empty>
            {gaps
              ? `We found none open in ${where}, but couldn't check every league.`
              : `None of Sleeper's top ${section.limit} are open in ${where}.`}
          </Empty>
        )}
      </Section>
      {rest.length > 0 && (
        <Section title={`Rising, but not open in ${where}`}>
          <CompactRows rows={rest} direction="add" />
        </Section>
      )}
    </>
  );
}
