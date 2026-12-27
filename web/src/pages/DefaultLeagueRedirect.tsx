import { Navigate } from "react-router-dom";
import { useLeaguesQuery } from "@/queries/leagues";
import { leaguePath, resolveDefaultLeague } from "@/lib/leaguePrefs";
import { Card } from "@/components/ui/card";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { CouldntCheck } from "@/components/CouldntCheck";
import { Skeleton } from "@/components/ui/skeleton";

// Resolves the default league — last-selected (localStorage) else first
// configured — and redirects to /league/:provider/:leagueId. Used by `/` and
// bare `/league`.
export default function DefaultLeagueRedirect() {
  const { data, error, isPending } = useLeaguesQuery();

  if (isPending) {
    return (
      <Card className="p-4">
        <div className="space-y-2">
          <Skeleton className="h-4 w-40" />
          <Skeleton className="h-4 w-72" />
        </div>
      </Card>
    );
  }

  if (error) {
    return (
      <CouldntCheck role="alert" className="px-4 py-3 text-sm text-foreground">
        <AlertTitle>Couldn't load leagues</AlertTitle>
        <AlertDescription>
          {error.message ?? "Failed to load configured leagues."}
        </AlertDescription>
      </CouldntCheck>
    );
  }

  const target = resolveDefaultLeague(data ?? []);
  if (!target) {
    return (
      <Alert>
        <AlertTitle>No leagues configured</AlertTitle>
        <AlertDescription>
          Add a league to the server configuration to get started.
        </AlertDescription>
      </Alert>
    );
  }

  return <Navigate to={leaguePath(target)} replace />;
}
