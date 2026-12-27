import { useEffect } from "react";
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

  return (
    <section className="space-y-4">
      <LeagueSwitcher />
      <h1 className="type-title wrap-break-word md:text-[2.125rem]">{name}</h1>

      {league.error ? (
        <LeagueDown provider={provider} onRetry={() => void league.refetch()} />
      ) : (
        <MyTeam
          key={`${provider}:${leagueId}`}
          provider={provider}
          leagueId={leagueId}
        />
      )}
    </section>
  );
}
