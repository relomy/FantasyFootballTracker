import { useEffect, type ReactNode } from "react";
import { useParams } from "react-router-dom";
import { writeLastLeague } from "@/lib/leaguePrefs";
import { useLeagueQuery } from "@/queries/league";
import { useLeaguesQuery } from "@/queries/leagues";
import { LeagueDown } from "@/features/my-team/LeagueDown";
import { MyTeam } from "@/features/my-team/MyTeam";
import LeagueSwitcher from "@/features/my-team/LeagueSwitcher";

/** The league's name: its own read's, else the configured list's while that is pending or failed. */
function useLeagueName(
  provider: string,
  leagueId: string,
  read: string | undefined,
): string {
  const configured = useLeaguesQuery().data?.find(
    (l) => l.provider === provider && l.leagueId === leagueId,
  );
  return read ?? configured?.name ?? "Teams";
}

export default function LeaguePage() {
  const { provider = "", leagueId = "" } = useParams();

  // URL is the source of truth; mirror it so `/` can redirect back next visit.
  useEffect(() => {
    if (provider && leagueId) writeLastLeague({ provider, leagueId });
  }, [provider, leagueId]);

  const league = useLeagueQuery(provider, leagueId);
  const name = useLeagueName(provider, leagueId, league.data?.name);

  const header = (action: ReactNode) => (
    <>
      <div className="flex items-center justify-between gap-3">
        <LeagueSwitcher />
        {action}
      </div>
      <h1
        tabIndex={-1}
        className="type-title wrap-break-word md:text-[2.125rem]"
      >
        {name}
      </h1>
    </>
  );

  return (
    <section className="space-y-4">
      {league.error ? (
        <>
          {header(null)}
          <LeagueDown
            provider={provider}
            onRetry={() => void league.refetch()}
          />
        </>
      ) : (
        <MyTeam
          key={`${provider}:${leagueId}`}
          provider={provider}
          leagueId={leagueId}
          header={header}
        />
      )}
    </section>
  );
}
