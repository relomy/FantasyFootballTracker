import { useMemo, useState, type ReactNode } from "react";
import { useViewingAs } from "@/hooks/useViewingAs";
import { cn } from "@/lib/utils";
import { useMatchupQuery } from "@/queries/matchup";
import { useRostersQuery } from "@/queries/roster";
import type { TeamWithPlayers } from "@/types/dtos";
import { ActivityFeed } from "./ActivityFeed";
import { DroppingSection } from "./DroppingSection";
import { LeagueDown } from "./LeagueDown";
import { LineupSection } from "./LineupSection";
import { MatchupCard } from "./MatchupCard";
import { OpenTeamLink } from "./OpenTeamLink";
import { OtherTeams } from "./OtherTeams";
import { TeamChooser } from "./TeamChooser";
import { TeamSkeleton } from "./TeamSkeleton";
import { useSleeperCounts } from "./useSleeperCounts";
import { YourTeam } from "./YourTeam";

type Props = { provider: string; leagueId: string };

/** The page's heading rows, given the button that opens your team once one is picked. */
type Header = (action: ReactNode) => ReactNode;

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
  header,
}: Props & { entries: TeamWithPlayers[]; header: Header }) {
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

  return (
    <>
      {header(
        mine && (
          <OpenTeamLink
            provider={provider}
            leagueId={leagueId}
            teamId={mine.team.teamId}
          />
        ),
      )}
      <Columns
        needs={
          !picking && (
            <>
              <LineupSection players={mine.players} />
              <DroppingSection
                key={mine.team.teamId}
                players={mine.players}
                counts={counts}
              />
            </>
          )
        }
        team={team}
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
      </Columns>
    </>
  );
}

/**
 * On phones: what needs you, your team, then the rest. From lg your team sits right of the
 * other two. With nothing that needs you (choosing a team), it all stacks.
 */
function Columns({
  needs,
  team,
  children,
}: {
  needs: ReactNode;
  team: ReactNode;
  children: ReactNode;
}) {
  const split = !!needs;
  return (
    <div
      className={cn(
        "grid items-start gap-6",
        split && "lg:grid-cols-2 lg:grid-rows-[auto_1fr] lg:gap-x-12",
      )}
    >
      {split && (
        <div className="min-w-0 space-y-6 lg:col-start-1 lg:row-start-1">
          {needs}
        </div>
      )}
      <div
        className={cn(
          "min-w-0",
          split && "lg:col-start-2 lg:row-span-2 lg:row-start-1",
        )}
      >
        {team}
      </div>
      <div
        className={cn(
          "min-w-0 space-y-6",
          split && "lg:col-start-1 lg:row-start-2",
        )}
      >
        {children}
      </div>
    </div>
  );
}

export function MyTeam({
  provider,
  leagueId,
  header,
}: Props & { header: Header }) {
  const rosters = useRostersQuery(provider, leagueId, true);

  if (rosters.error) {
    return (
      <>
        {header(null)}
        <LeagueDown
          provider={provider}
          onRetry={() => void rosters.refetch()}
        />
      </>
    );
  }
  // Placeholder data is the previous league's teams.
  if (!rosters.data || rosters.isPlaceholderData) {
    return (
      <>
        {header(null)}
        <TeamSkeleton />
      </>
    );
  }
  return (
    <Loaded
      provider={provider}
      leagueId={leagueId}
      entries={rosters.data.teams}
      header={header}
    />
  );
}
