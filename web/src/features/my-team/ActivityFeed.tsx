import { useMemo } from "react";
import { useActivityQuery } from "@/queries/activity";
import type { Team } from "@/types/dtos";
import { RecentActivity } from "./RecentActivity";

/** Reads the league's Recent activity and shows it, with the Viewing as team marked (you). */
export function ActivityFeed({
  provider,
  leagueId,
  viewingTeamId,
  teams,
}: {
  provider: string;
  leagueId: string;
  viewingTeamId: string | null;
  teams: Team[];
}) {
  const activity = useActivityQuery(provider, leagueId, true);
  const teamNames = useMemo(
    () => Object.fromEntries(teams.map((t) => [t.teamId, t.name])),
    [teams],
  );
  return (
    <RecentActivity
      entries={activity.data}
      error={activity.error?.message ?? null}
      viewingTeamId={viewingTeamId}
      teamNames={teamNames}
    />
  );
}
