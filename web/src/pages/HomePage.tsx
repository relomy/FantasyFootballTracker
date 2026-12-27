import { useId, useState } from "react";
import { Link } from "react-router-dom";
import { LeagueChips } from "@/components/LeagueChips";
import { ErrorState, LoadingState } from "@/components/LoadStates";
import { PickTeam } from "@/components/PickTeam";
import { InjuryLine } from "@/features/home/InjuryLine";
import { QuietOnSleeper } from "@/features/home/QuietOnSleeper";
import { TopLine } from "@/features/home/TopLine";
import { WorthAdding } from "@/features/home/WorthAdding";
import { useTodaysAdds } from "@/features/home/useTodaysAdds";
import { useInjuryNews } from "@/features/home/useInjuryNews";
import { useMyTeams } from "@/features/home/useMyTeams";
import { DEFAULT_PANEL, panelOf } from "@/lib/expertPanels";
import { buildLeagueMeta, labelLeagues } from "@/lib/leagueMeta";
import { useLeaguesQuery } from "@/queries/leagues";
import type { ConfiguredLeague } from "@/types/dtos";

const order = () => {
  const { label, plural } = panelOf(DEFAULT_PANEL);
  return `In the ${label}${plural ? "'" : "'s"} order`;
};

function Key() {
  return (
    <p className="flex flex-wrap gap-x-4 px-4 pb-3.5 text-[13px] text-muted-foreground">
      {[
        ["bg-add-now", "Add now"],
        ["bg-wait", "On waivers until the day shown"],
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

// Two columns on a wide screen: what's being added, then what the experts have that isn't.
function Adding({ leagues }: { leagues: ConfiguredLeague[] }) {
  const [selected, setSelected] = useState<string | null>(null);
  const adds = useTodaysAdds();
  const mine = useMyTeams(leagues);
  const news = useInjuryNews(mine);
  const labelled = labelLeagues(leagues);
  const chosen = labelled.find((l) => l.key === selected);
  const view = {
    leagues: chosen ? [chosen] : labelled,
    code: chosen?.meta.code,
  };
  const down = new Set(mine.teams.filter((l) => !l.team).map((l) => l.key));
  // With no team picked anywhere there is nothing of yours to report on.
  const nonePicked = !mine.pending && mine.noTeam.length === leagues.length;
  const worthId = useId();
  const quietId = useId();
  return (
    <>
      {nonePicked ? (
        <div className="mt-3">
          <PickTeam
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
              leagues={leagues}
              meta={buildLeagueMeta(leagues)}
              selected={selected}
              onSelect={setSelected}
              failed={down}
            />
          </div>
          <Key />
          <WorthAdding adds={adds} leagues={leagues} view={view} />
        </section>
        <section aria-labelledby={quietId} className="min-w-0">
          <h2
            id={quietId}
            className="lg:type-title px-4 text-base font-[650] text-foreground"
          >
            Ranked by both experts, quiet on Sleeper
          </h2>
          <p className="px-4 pt-1 pb-2.5 text-sm text-muted-foreground">
            {order()}
          </p>
          <QuietOnSleeper adds={adds} leagues={leagues} view={view} />
          <Link
            to="/trending"
            className="flex min-h-11 items-center justify-between border-t border-border px-4 py-3.5 font-semibold"
          >
            See everyone in Market
            <span aria-hidden="true">›</span>
          </Link>
        </section>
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
  return <Adding leagues={data} />;
}

export default function HomePage() {
  return (
    <div className="-mx-4 md:mx-auto md:max-w-[1140px]">
      <TopLine />
      <Leagues />
    </div>
  );
}
