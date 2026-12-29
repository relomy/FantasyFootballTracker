import { useRef, useState } from "react";
import { flushSync } from "react-dom";
import { UnderlineTabs } from "@/components/UnderlineTabs";
import { cn } from "@/lib/utils";
import { usePlayoffsQuery } from "@/queries/playoffs";
import type { TeamWithPlayers } from "@/types/dtos";
import { MovesTab } from "./MovesTab";
import { PlayoffsTab } from "./PlayoffsTab";
import { StandingsTab } from "./StandingsTab";
import { WeekTab } from "./WeekTab";

const TABS = [
  { value: "standings", label: "Standings" },
  { value: "week", label: "This week" },
  { value: "playoffs", label: "Playoffs" },
  { value: "moves", label: "Moves" },
] as const;

type Tab = (typeof TABS)[number]["value"];

/**
 * The Playoffs tab shows once the playoffs start. A failed read shows it too: not knowing is not
 * the same as no playoffs.
 */
function useTabs(provider: string, leagueId: string) {
  const playoffs = usePlayoffsQuery(provider, leagueId);
  const [chosen, setTab] = useState<Tab>("standings");
  const show = playoffs.data
    ? playoffs.data.bracket !== null
    : playoffs.errorUpdateCount > 0;
  const options = TABS.filter((t) => show || t.value !== "playoffs");
  const tab = options.some((t) => t.value === chosen) ? chosen : "standings";
  const section = useRef<HTMLElement>(null);
  // Focus follows to the tab the button opens; the button itself is gone by then.
  const seeWeek = () => {
    flushSync(() => setTab("week"));
    section.current
      ?.querySelector<HTMLButtonElement>('[aria-pressed="true"]')
      ?.focus();
  };
  return { tab, options, setTab, section, seeWeek };
}

type PanelProps = {
  provider: string;
  leagueId: string;
  teams: TeamWithPlayers["team"][];
  mine: TeamWithPlayers | undefined;
  onView: (teamId: string) => void;
  onPickTeam: () => void;
  onSeeWeek: () => void;
};

/** The chosen tab's content. */
function Panel({ tab, ...props }: PanelProps & { tab: Tab }) {
  const { provider, leagueId, teams, mine } = props;
  const mineId = mine?.team.teamId ?? null;
  if (tab === "standings")
    return <StandingsTab teams={teams} mineId={mineId} onView={props.onView} />;
  if (tab === "week")
    return (
      <WeekTab
        provider={provider}
        leagueId={leagueId}
        mine={mine}
        onPickTeam={props.onPickTeam}
      />
    );
  if (tab === "playoffs")
    return (
      <PlayoffsTab
        provider={provider}
        leagueId={leagueId}
        mineId={mineId}
        onSeeWeek={props.onSeeWeek}
      />
    );
  return (
    <MovesTab
      provider={provider}
      leagueId={leagueId}
      teams={teams}
      mineId={mineId}
    />
  );
}

/** The rest of the league: standings, your matchup, the playoffs and the moves made. */
export function AroundTheLeague({
  provider,
  leagueId,
  entries,
  mine,
  onView,
  onPickTeam,
}: {
  provider: string;
  leagueId: string;
  entries: TeamWithPlayers[];
  /** The Viewing-as team, whichever team the page is showing. */
  mine: TeamWithPlayers | undefined;
  onView: (teamId: string) => void;
  onPickTeam: () => void;
}) {
  const { tab, options, setTab, section, seeWeek } = useTabs(
    provider,
    leagueId,
  );
  return (
    <section ref={section} aria-labelledby="around-h">
      <h2 id="around-h" className="type-title pb-2">
        Around the league
      </h2>
      <UnderlineTabs
        label="League view"
        options={options}
        value={tab}
        onChange={setTab}
        className={cn(options.length > 3 && "grid-cols-[repeat(4,auto)]")}
      />
      <Panel
        tab={tab}
        provider={provider}
        leagueId={leagueId}
        teams={entries.map((e) => e.team)}
        mine={mine}
        onView={onView}
        onPickTeam={onPickTeam}
        onSeeWeek={seeWeek}
      />
    </section>
  );
}
