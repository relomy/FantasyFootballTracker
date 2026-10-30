import { useEffect } from "react";
import { useParams } from "react-router-dom";
import { writeLastLeague } from "@/lib/leaguePrefs";
import { useLeagueQuery } from "@/queries/league";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { MyTeam } from "@/features/my-team/MyTeam";

export default function LeaguePage() {
  const { provider = "", leagueId = "" } = useParams();

  // URL is the source of truth; mirror it so `/` can redirect back next visit.
  useEffect(() => {
    if (provider && leagueId) writeLastLeague({ provider, leagueId });
  }, [provider, leagueId]);

  const league = useLeagueQuery(provider, leagueId);

  return (
    <section className="space-y-4">
      <h1 className="text-sm text-muted-foreground">
        {league.data
          ? `${league.data.name} · ${league.data.season} season`
          : "My team"}
      </h1>

      {league.error && (
        <Alert variant="destructive">
          <AlertTitle>Request failed</AlertTitle>
          <AlertDescription>
            {league.error.message ?? "Something went wrong."}
          </AlertDescription>
        </Alert>
      )}

      {league.data && <MyTeam provider={provider} leagueId={leagueId} />}
    </section>
  );
}
