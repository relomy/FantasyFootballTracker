import { useMemo, useState } from "react";
import { useViewingAs } from "@/hooks/useViewingAs";
import { sleeperCounts } from "@/lib/sleeperCounts";
import { cn } from "@/lib/utils";
import { useMatchupQuery } from "@/queries/matchup";
import { useRostersQuery } from "@/queries/roster";
import { useTrendingPlayers } from "@/queries/trending";
import type { TeamWithPlayers } from "@/types/dtos";
import { ActivityFeed } from "./ActivityFeed";
import { LeagueDown } from "./LeagueDown";
import { MatchupCard } from "./MatchupCard";
import { OtherTeams } from "./OtherTeams";
import { TeamChooser } from "./TeamChooser";
import { TeamSkeleton } from "./TeamSkeleton";
import { YourTeam } from "./YourTeam";

type Props = { provider: string; leagueId: string };

// The most the API returns, so as many rostered players as possible show their counts.
const COUNTS_LIMIT = 100;

/** Add and drop counts for rostered players, from the last day and the last week. */
function useSleeperCounts() {
  const day = useTrendingPlayers(24, COUNTS_LIMIT);
  const week = useTrendingPlayers(168, COUNTS_LIMIT);
  const counts = sleeperCounts(day.data, week.data);
  return {
    of: counts.of,
    failed: counts.failed || !!day.error || !!week.error,
  };
}

function Matchup({ provider, leagueId, teamId }: Props & { teamId: string }) {
  const matchup = useMatchupQuery(provider, leagueId, teamId);
  return (
    <MatchupCard
      matchup={matchup.data}
      error={matchup.error?.message ?? null}
    />
  );
}

/** My team body: needs an explicit "Viewing as" team; never guesses one (#46). */
function Loaded({
  provider,
  leagueId,
  entries,
}: Props & { entries: TeamWithPlayers[] }) {
  const teams = useMemo(() => entries.map((e) => e.team), [entries]);
  const viewing = useViewingAs({ provider, leagueId }, teams);
  const mine = entries.find((e) => e.team.teamId === viewing.teamId);
  const counts = useSleeperCounts();
  const [choosing, setChoosing] = useState(false);
  const pick = (teamId: string) => {
    viewing.select(teamId);
    setChoosing(false);
  };
  const picking = !mine || choosing;

  const team = picking ? (
    <TeamChooser
      provider={provider}
      teams={teams}
      onPick={pick}
      onCancel={mine ? () => setChoosing(false) : undefined}
    />
  ) : (
    <YourTeam
      key={mine.team.teamId}
      players={mine.players}
      countsOf={counts.of}
      countsFailed={counts.failed}
      onChangeTeam={() => setChoosing(true)}
    />
  );

  // From lg the team sits on the right of the sections that follow it on phones. Choosing a
  // team is the one thing to do, so it stays on top at every width.
  return (
    <div
      className={cn(
        "grid items-start gap-6",
        !picking && "lg:grid-cols-2 lg:gap-x-12",
      )}
    >
      <div
        className={cn("min-w-0", !picking && "lg:col-start-2 lg:row-start-1")}
      >
        {team}
      </div>
      <div
        className={cn(
          "min-w-0 space-y-6",
          !picking && "lg:col-start-1 lg:row-start-1",
        )}
      >
        {mine && (
          <Matchup
            provider={provider}
            leagueId={leagueId}
            teamId={mine.team.teamId}
          />
        )}
        <ActivityFeed
          provider={provider}
          leagueId={leagueId}
          viewingTeamId={viewing.teamId}
          teams={teams}
        />
        <OtherTeams
          title={mine ? "Other teams" : "Teams"}
          teams={entries.filter((e) => e.team.teamId !== viewing.teamId)}
          onView={pick}
        />
      </div>
    </div>
  );
}

export function MyTeam({ provider, leagueId }: Props) {
  const rosters = useRostersQuery(provider, leagueId, true);

  if (rosters.error) {
    return (
      <LeagueDown provider={provider} onRetry={() => void rosters.refetch()} />
    );
  }
  // Placeholder data is the previous league's teams.
  if (!rosters.data || rosters.isPlaceholderData) return <TeamSkeleton />;
  return (
    <Loaded
      provider={provider}
      leagueId={leagueId}
      entries={rosters.data.teams}
    />
  );
}
