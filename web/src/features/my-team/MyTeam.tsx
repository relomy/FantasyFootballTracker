import { useMemo, useState, type ReactNode } from "react";
import { AroundTheLeague } from "@/features/league/AroundTheLeague";
import { useViewingAs } from "@/hooks/useViewingAs";
import { cn } from "@/lib/utils";
import { useRostersQuery } from "@/queries/roster";
import type { TeamWithPlayers } from "@/types/dtos";
import { DroppingSection } from "./DroppingSection";
import { LeagueDown } from "./LeagueDown";
import { LineupSection } from "./LineupSection";
import { OpenTeamLink } from "./OpenTeamLink";
import { TeamChooser } from "./TeamChooser";
import { TeamSkeleton } from "./TeamSkeleton";
import { useSleeperCounts, type SleeperCounts } from "./useSleeperCounts";
import { useViewedTeam } from "./useViewedTeam";
import { ViewingBar } from "./ViewingBar";
import type { Whose } from "./whose";
import { YourTeam } from "./YourTeam";

type Props = { provider: string; leagueId: string };

/** The page's heading rows, given the button that opens your team once one is picked. */
type Header = (action: ReactNode) => ReactNode;

/**
 * Which team the page shows: a viewed one, else the Viewing-as team, else (none picked, or
 * changing it) none, which is the chooser.
 */
function useTeamOnPage(
  { provider, leagueId }: Props,
  entries: TeamWithPlayers[],
) {
  const teams = useMemo(() => entries.map((e) => e.team), [entries]);
  const viewing = useViewingAs({ provider, leagueId }, teams);
  const mine = entries.find((e) => e.team.teamId === viewing.teamId);
  const { viewed, view, back, bar } = useViewedTeam(entries, mine?.team.teamId);
  const [choosing, setChoosing] = useState(false);
  const [sentToChooser, setSentToChooser] = useState(0);
  const own = choosing ? undefined : mine;
  return {
    teams,
    mine,
    viewed,
    shown: viewed ?? own,
    view,
    back,
    bar,
    sentToChooser,
    pick: (teamId: string) => {
      viewing.select(teamId);
      setChoosing(false);
    },
    change: () => setChoosing(true),
    keep: mine ? () => setChoosing(false) : undefined,
    /** Sends the user to the list of teams to say which is theirs. */
    pickTeam: () => {
      if (viewed) back();
      setSentToChooser((n) => n + 1);
    },
  };
}

/** My team body: needs an explicit "Viewing as" team; never guesses one (#46). */
function Loaded({
  provider,
  leagueId,
  entries,
  header,
}: Props & { entries: TeamWithPlayers[]; header: Header }) {
  const {
    teams,
    mine,
    viewed,
    shown,
    view,
    back,
    bar,
    sentToChooser,
    pick,
    change,
    keep,
    pickTeam,
  } = useTeamOnPage({ provider, leagueId }, entries);
  const counts = useSleeperCounts();
  const opened = viewed ?? mine;

  return (
    <>
      {header(
        opened && (
          <OpenTeamLink
            provider={provider}
            leagueId={leagueId}
            teamId={opened.team.teamId}
          />
        ),
      )}
      {viewed && (
        <ViewingBar
          ref={bar}
          team={viewed.team}
          backLabel={mine ? "Your team" : "Pick your team"}
          onBack={mine ? back : pickTeam}
        />
      )}
      <Columns
        needs={
          shown && (
            <Needs
              entry={shown}
              whose={viewed ? "theirs" : "yours"}
              counts={counts}
            />
          )
        }
        team={
          shown ? (
            <YourTeam
              key={shown.team.teamId}
              players={shown.players}
              countsOf={counts.of}
              countsFailed={counts.failed}
              onChangeTeam={viewed ? undefined : change}
            />
          ) : (
            <TeamChooser
              provider={provider}
              teams={teams}
              onPick={pick}
              onCancel={keep}
              focusRequest={sentToChooser}
            />
          )
        }
      >
        <AroundTheLeague
          provider={provider}
          leagueId={leagueId}
          entries={entries}
          mine={mine}
          onView={view}
          onPickTeam={pickTeam}
        />
      </Columns>
    </>
  );
}

/** What needs doing about a team; only yours can act on what others are dropping. */
function Needs({
  entry,
  whose,
  counts,
}: {
  entry: TeamWithPlayers;
  whose: Whose;
  counts: SleeperCounts;
}) {
  return (
    <>
      <LineupSection players={entry.players} whose={whose} />
      {whose === "yours" && (
        <DroppingSection
          key={entry.team.teamId}
          players={entry.players}
          counts={counts}
        />
      )}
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
