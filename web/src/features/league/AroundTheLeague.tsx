import { useState } from "react";
import { UnderlineTabs } from "@/components/UnderlineTabs";
import type { TeamWithPlayers } from "@/types/dtos";
import { MovesTab } from "./MovesTab";
import { StandingsTab } from "./StandingsTab";
import { WeekTab } from "./WeekTab";

const TABS = [
  { value: "standings", label: "Standings" },
  { value: "week", label: "This week" },
  { value: "moves", label: "Moves" },
] as const;

type Tab = (typeof TABS)[number]["value"];

/** The rest of the league: standings, your matchup and the moves made. */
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
  const [tab, setTab] = useState<Tab>("standings");
  const teams = entries.map((e) => e.team);
  const mineId = mine?.team.teamId ?? null;
  return (
    <section aria-labelledby="around-h">
      <h2 id="around-h" className="type-title pb-2">
        Around the league
      </h2>
      <UnderlineTabs
        label="League view"
        options={[...TABS]}
        value={tab}
        onChange={setTab}
      />
      {tab === "standings" && (
        <StandingsTab teams={teams} mineId={mineId} onView={onView} />
      )}
      {tab === "week" && (
        <WeekTab
          provider={provider}
          leagueId={leagueId}
          mine={mine}
          onPickTeam={onPickTeam}
        />
      )}
      {tab === "moves" && (
        <MovesTab
          provider={provider}
          leagueId={leagueId}
          teams={teams}
          mineId={mineId}
        />
      )}
    </section>
  );
}
