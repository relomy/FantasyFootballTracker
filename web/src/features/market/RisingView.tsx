import { isAvailable } from "@/lib/ownershipStates";
import { CompactRows, type Note } from "./CompactRows";
import { HeatRows, type HeatRow } from "./HeatRows";
import { Empty, Section } from "./Section";
import {
  gapNotes,
  largestCount,
  rowsOf,
  type TrendingViewProps,
} from "./trendingLeagues";

const open = ({ leagues }: HeatRow) =>
  leagues.some((l) => l.state && isAvailable(l.state.state));

function notesFor({ leagues }: HeatRow): Note[] {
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
  const rows = rowsOf(props);
  const could = rows.filter(open);
  const rest = rows
    .filter((r) => !open(r))
    .map((r) => ({ player: r.player, count: r.count, notes: notesFor(r) }));
  const gaps = rows.some((r) =>
    r.leagues.some((l) => l.state?.state === "unknown"),
  );
  return (
    <>
      <Section title="You could add" bleed>
        {could.length > 0 ? (
          <HeatRows
            rows={could}
            direction="add"
            max={largestCount(section)}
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
