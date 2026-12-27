// The line under the date: injuries to your starters that are new since you last looked.
import { useCallback, useState } from "react";
import { CouldntCheck } from "@/components/CouldntCheck";
import { Link } from "react-router-dom";
import { injurySentence, SEVERITY_TONE } from "@/lib/injury";
import type { InjuryNews, NewInjury } from "@/lib/injuryNews";
import type { LabelledLeague } from "@/lib/leagueMeta";
import { leaguePath } from "@/lib/leaguePrefs";
import { MISSING } from "./missing";

const SHOWN = 3;
const LINE =
  "flex min-h-11 items-center gap-2.5 border-b border-border px-4 py-2.5 text-[14.5px] text-muted-foreground";

const list = (codes: string[]) => new Intl.ListFormat("en-US").format(codes);

function Line({
  to,
  linkRef,
  children,
}: {
  to: string;
  linkRef?: React.Ref<HTMLAnchorElement>;
  children: React.ReactNode;
}) {
  return (
    <Link ref={linkRef} to={to} className={LINE}>
      <span className="min-w-0 flex-1">{children}</span>
      <span aria-hidden="true">›</span>
    </Link>
  );
}

function Row({
  row,
  leagues,
  linkRef,
}: {
  row: NewInjury;
  leagues: LabelledLeague[];
  linkRef?: React.Ref<HTMLAnchorElement>;
}) {
  const hurt = leagues.filter((l) => row.leagues.includes(l.key));
  const { lead, status } = injurySentence(row.injury);
  const tone = SEVERITY_TONE[row.injury.severity];
  const first = hurt[0];
  return (
    <Line to={first ? leaguePath(first.league) : "/league"} linkRef={linkRef}>
      <span className="text-base font-[620] text-foreground">
        {`${row.player.fullName} ${lead ? `${lead} ` : ""}`}
        <span className={tone}>{status}</span>
      </span>
      <span className="ml-2 text-sm">
        {hurt.map((l) => l.meta.code).join(", ")}
      </span>
    </Line>
  );
}

/** Injured starters with nothing to compare with; null when there are none. */
function uncomparedText(
  { uncompared, clear, unchecked }: InjuryNews,
  codes: (keys: string[]) => string[],
) {
  const { count, leagues } = uncompared;
  if (count === 0) return null;
  const everywhere = leagues.length === clear.length + unchecked.length;
  const where = everywhere ? "" : ` in ${list(codes(leagues))}`;
  return `${count} of your starters${where} ${count === 1 ? "is" : "are"} injured`;
}

/** The one line when nothing is new; null when there is nothing that can be said. */
function quietText(news: InjuryNews, codes: (keys: string[]) => string[]) {
  const { count, leagues } = news.uncompared;
  if (news.rows.length > 0 || (!news.compared && count > 0)) return null;
  const clear = codes(news.clear.filter((key) => !leagues.includes(key)));
  if (clear.length === 0) return null;
  const partial = news.unchecked.length > 0 || count > 0;
  if (news.compared)
    return `No new injuries in ${partial ? list(clear) : "your lineups"}`;
  return `None of your starters${partial ? ` in ${list(clear)}` : ""} are injured`;
}

/** The new injuries, three until the rest are asked for. */
function Rows({
  rows,
  leagues,
}: {
  rows: NewInjury[];
  leagues: LabelledLeague[];
}) {
  const [all, setAll] = useState(false);
  const more = rows.length - SHOWN;
  // The button goes away, so the first row it revealed takes focus.
  const revealed = useCallback((row: HTMLAnchorElement | null) => {
    row?.focus();
  }, []);
  return (
    <>
      {(all ? rows : rows.slice(0, SHOWN)).map((row, i) => (
        <Row
          key={row.player.playerId}
          row={row}
          leagues={leagues}
          linkRef={all && i === SHOWN ? revealed : undefined}
        />
      ))}
      {!all && more > 0 && (
        <button
          type="button"
          aria-expanded={false}
          onClick={() => setAll(true)}
          className={`${LINE} w-full text-left`}
        >{`and ${more} more`}</button>
      )}
    </>
  );
}

function News({
  news,
  leagues,
}: {
  news: InjuryNews;
  leagues: LabelledLeague[];
}) {
  const codes = (keys: string[]) =>
    leagues.filter((l) => keys.includes(l.key)).map((l) => l.meta.code);
  const uncompared = uncomparedText(news, codes);
  const quiet = quietText(news, codes);
  return (
    <>
      <Rows rows={news.rows} leagues={leagues} />
      {uncompared && <Line to="/league">{uncompared}</Line>}
      {quiet && <Line to="/league">{quiet}</Line>}
      {news.unchecked.length > 0 && (
        <CouldntCheck
          as="p"
          className={MISSING}
        >{`Couldn't check injuries in ${list(codes(news.unchecked))}.`}</CouldntCheck>
      )}
    </>
  );
}

export function InjuryLine({
  news,
  leagues,
}: {
  /** Null while being checked. */
  news: InjuryNews | null;
  leagues: LabelledLeague[];
}) {
  return (
    <div className="mt-3 border-t border-border">
      {news ? (
        <News news={news} leagues={leagues} />
      ) : (
        <div role="status" className={LINE}>
          <span className="sr-only">Loading your injuries…</span>
          <span aria-hidden="true" className="h-3.5 w-48 rounded bg-muted" />
        </div>
      )}
    </div>
  );
}
