// The line under the date: injuries to your starters that are new since you last looked.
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

function Line({ to, children }: { to: string; children: React.ReactNode }) {
  return (
    <Link to={to} className={LINE}>
      <span className="min-w-0 flex-1">{children}</span>
      <span aria-hidden="true">›</span>
    </Link>
  );
}

function Row({ row, leagues }: { row: NewInjury; leagues: LabelledLeague[] }) {
  const hurt = leagues.filter((l) => row.leagues.includes(l.key));
  const { lead, status } = injurySentence(row.injury);
  const tone = SEVERITY_TONE[row.injury.severity];
  const first = hurt[0];
  return (
    <Line to={first ? leaguePath(first.league) : "/league"}>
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

function injuredStarters(count: number, clear: string[] | null): string {
  if (count === 1) return "1 of your starters is injured";
  if (count > 1) return `${count} of your starters are injured`;
  const where = clear ? ` in ${list(clear)}` : "";
  return `None of your starters${where} are injured`;
}

/** The one line when nothing is new; null when there is nothing that can be said. */
function quietText(news: InjuryNews, codes: (keys: string[]) => string[]) {
  const gaps = news.unchecked.length > 0;
  const clear = codes(news.clear);
  if (news.first !== null && news.first > 0)
    return injuredStarters(news.first, null);
  if (clear.length === 0) return null;
  if (news.first === 0) return injuredStarters(0, gaps ? clear : null);
  return `No new injuries in ${gaps ? list(clear) : "your lineups"}`;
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
  const more = news.rows.length - SHOWN;
  const quiet = news.rows.length === 0 ? quietText(news, codes) : null;
  return (
    <>
      {news.rows.slice(0, SHOWN).map((row) => (
        <Row key={row.player.playerId} row={row} leagues={leagues} />
      ))}
      {more > 0 && <Line to="/league">{`and ${more} more`}</Line>}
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
