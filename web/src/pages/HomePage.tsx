import { useId, useState } from "react";
import { Link } from "react-router-dom";
import { LeagueChips } from "@/components/LeagueChips";
import { ErrorState, LoadingState } from "@/components/LoadStates";
import { PickTeam } from "@/components/PickTeam";
import { InjuryLine } from "@/features/home/InjuryLine";
import { OnTheMove } from "@/features/home/OnTheMove";
import { QuietOnSleeper } from "@/features/home/QuietOnSleeper";
import { TopLine } from "@/features/home/TopLine";
import { WorthAdding } from "@/features/home/WorthAdding";
import { useTodaysMoves } from "@/features/home/useTodaysMoves";
import { useInjuryNews } from "@/features/home/useInjuryNews";
import { useMyTeams } from "@/features/standing/useMyTeams";
import { labelLeagues, leaguesInView } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import type { ConfiguredLeague } from "@/types/dtos";

function Key() {
  return (
    <p className="flex flex-wrap gap-x-4 px-4 pb-3.5 text-[13px] text-muted-foreground">
      {[
        ["bg-add-now-cell dark:bg-add-now", "Add now"],
        ["bg-wait-cell dark:bg-wait", "On waivers until the day shown"],
      ].map(([tone, label]) => (
        <span key={label} className="flex items-center gap-1.5">
          <span
            aria-hidden="true"
            className={`size-[9px] rounded-[3px] ${tone}`}
          />
          {label}
        </span>
      ))}
    </p>
  );
}

// Everything under the top line. Two columns on a wide screen: what's being added, then what the
// experts have that isn't and your own players on the move.
function HomeBody({ leagues }: { leagues: ConfiguredLeague[] }) {
  const [selected, setSelected] = useState<string | null>(null);
  const moves = useTodaysMoves();
  const { adds } = moves;
  const mine = useMyTeams(leagues);
  const news = useInjuryNews(mine);
  const labelled = labelLeagues(leagues);
  const view = leaguesInView(labelled, selected);
  const down = new Set(mine.failed.map((l) => l.key));
  const worthId = useId();
  const quietId = useId();
  return (
    <>
      {/* With no team picked anywhere there is nothing of yours to report on. */}
      {mine.nonePicked ? (
        <div className="mt-3">
          <PickTeam
            className="mx-4"
            leagues={mine.noTeam}
            to="to see your new injuries and your players on the move."
          />
        </div>
      ) : (
        <InjuryLine news={news} leagues={labelled} />
      )}
      <div className="mt-6 grid items-start gap-y-7 lg:grid-cols-2 lg:gap-x-12">
        <section aria-labelledby={worthId} className="min-w-0">
          <h1 id={worthId} className="type-title px-4">
            Worth adding
          </h1>
          <p className="px-4 pt-1.5 text-sm text-muted-foreground">
            Open in your leagues, most added on Sleeper today
          </p>
          <div className="px-4 pt-3.5 pb-3">
            <LeagueChips
              leagues={labelled}
              selected={selected}
              onSelect={setSelected}
              failed={down}
            />
          </div>
          <Key />
          <WorthAdding adds={adds} leagues={leagues} view={view} />
        </section>
        <div className="flex min-w-0 flex-col gap-y-7">
          <section aria-labelledby={quietId} className="min-w-0">
            <h2
              id={quietId}
              className="lg:type-title px-4 text-base font-[650] text-foreground"
            >
              Ranked by both experts, quiet on Sleeper
            </h2>
            <QuietOnSleeper adds={adds} leagues={leagues} view={view} />
            <Link
              to="/trending"
              className="flex min-h-11 items-center justify-between border-t border-border px-4 py-3.5 font-semibold"
            >
              See everyone in Market
              <span aria-hidden="true">›</span>
            </Link>
          </section>
          <OnTheMove moves={moves} mine={mine} leagues={leagues} view={view} />
        </div>
      </div>
    </>
  );
}

function Leagues() {
  const { data, isPending, isError } = useLeaguesQuery();
  if (isError)
    return (
      <div className="px-4">
        <ErrorState message="Couldn't load your leagues. Please try again." />
      </div>
    );
  if (isPending)
    return (
      <div className="px-4">
        <LoadingState label="Loading your leagues…" />
      </div>
    );
  if (data.length === 0)
    return (
      <p className="mt-6 px-4">
        No leagues configured. Add a league to the server configuration to get
        started.
      </p>
    );
  return <HomeBody leagues={data} />;
}

export default function HomePage() {
  return (
    <div className="-mx-4 md:mx-auto md:max-w-[1140px]">
      <TopLine />
      <Leagues />
    </div>
  );
}
