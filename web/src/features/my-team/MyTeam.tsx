import { useCallback, useMemo, useRef, useState, type ReactNode } from "react";
import { AroundTheLeague } from "@/features/league/AroundTheLeague";
import { useViewingAs } from "@/hooks/useViewingAs";
import { cn } from "@/lib/utils";
import { useRostersQuery } from "@/queries/roster";
import type { Team, TeamWithPlayers } from "@/types/dtos";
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

/** The list of teams to say which is yours, and whether it has been asked for again. */
function useTeamChooser(teams: Team[], select: (teamId: string) => void) {
  const [choosing, setChoosing] = useState(false);
  const [sent, setSent] = useState(0);
  // Cancelling takes the focused button away, so the one that opened the list takes focus back.
  const returning = useRef(false);
  const changeRef = useCallback((button: HTMLButtonElement | null) => {
    if (!button || !returning.current) return;
    returning.current = false;
    button.focus();
  }, []);
  /** Sends focus to the list. */
  const send = () => setSent((n) => n + 1);
  return {
    choosing,
    change: () => {
      setChoosing(true);
      send();
    },
    changeRef,
    send,
    props: (mine: TeamWithPlayers | undefined) => ({
      teams,
      focusRequest: sent,
      onPick: (teamId: string) => {
        select(teamId);
        setChoosing(false);
      },
      onCancel: mine
        ? () => {
            returning.current = true;
            setChoosing(false);
          }
        : undefined,
    }),
  };
}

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
  const chooser = useTeamChooser(teams, viewing.select);
  const own = chooser.choosing ? undefined : mine;
  const whose: Whose = viewed ? "theirs" : "yours";
  const entry = viewed ?? own;
  /** Sends the user to the list of teams to say which is theirs. */
  const pickTeam = () => {
    if (viewed) back();
    chooser.send();
  };
  return {
    /** The team whose page can be opened at the provider. */
    opened: viewed ?? mine,
    shown: entry && { entry, whose },
    viewingBar: viewed && {
      ref: bar,
      team: viewed.team,
      backLabel: mine ? "Your team" : "Pick your team",
      onBack: mine ? back : pickTeam,
    },
    chooser: chooser.props(mine),
    change: chooser.change,
    changeRef: chooser.changeRef,
    around: { mine, onView: view, onPickTeam: pickTeam },
  };
}

/** My team body: needs an explicit "Viewing as" team; never guesses one (#46). */
function Loaded({
  provider,
  leagueId,
  entries,
  header,
}: Props & { entries: TeamWithPlayers[]; header: Header }) {
  const onPage = useTeamOnPage({ provider, leagueId }, entries);
  const { opened, shown, viewingBar, chooser, around } = onPage;
  const counts = useSleeperCounts();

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
      {viewingBar && <ViewingBar {...viewingBar} />}
      <Columns
        needs={shown && <Needs {...shown} counts={counts} />}
        team={
          shown ? (
            <YourTeam
              key={shown.entry.team.teamId}
              players={shown.entry.players}
              countsOf={counts.of}
              countsFailed={counts.failed}
              countsStale={counts.stale}
              whose={shown.whose}
              onChangeTeam={onPage.change}
              changeRef={onPage.changeRef}
            />
          ) : (
            <TeamChooser provider={provider} {...chooser} />
          )
        }
      >
        <AroundTheLeague
          provider={provider}
          leagueId={leagueId}
          entries={entries}
          {...around}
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
