import { useMemo } from "react";
import { useViewingAs } from "@/hooks/useViewingAs";
import { buildStatusLookup, worthALook } from "@/lib/crossReference";
import { useRostersQuery } from "@/queries/roster";
import { useTrendingPlayers } from "@/queries/trending";
import { useWaiversQuery } from "@/queries/waivers";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { ActivityFeed } from "./ActivityFeed";
import { OtherTeams } from "./OtherTeams";
import { RosterList } from "./RosterList";
import { TeamSummary } from "./TeamSummary";
import { TeamPicker } from "./TeamPicker";
import { WorthALook } from "./WorthALook";

type Props = { provider: string; leagueId: string };

// Display limit for the Worth a look list only; the Targets count is never capped.
const WORTH_A_LOOK_ROWS = 5;

/** Without the league's Recent activity, roster statuses such as Just added are incomplete, not empty. */
function MovesUnavailable({ failed }: { failed: boolean }) {
  if (!failed) {
    return null;
  }
  return (
    <Alert variant="destructive">
      <AlertDescription>
        Recent activity is unavailable, so roster statuses such as Just added
        are incomplete.
      </AlertDescription>
    </Alert>
  );
}

/** My team body: needs an explicit "Viewing as" team; never guesses one (#46). */
export function MyTeam({ provider, leagueId }: Props) {
  const rosters = useRostersQuery(provider, leagueId, true);
  const waivers = useWaiversQuery(provider, leagueId, undefined, true);
  const trending = useTrendingPlayers(24);
  const entries = useMemo(() => rosters.data?.teams ?? [], [rosters.data]);
  const teams = useMemo(() => entries.map((e) => e.team), [entries]);
  const viewing = useViewingAs({ provider, leagueId }, teams);
  const mine = entries.find((e) => e.team.teamId === viewing.teamId) ?? null;
  const moves = useMemo(() => waivers.data ?? [], [waivers.data]);
  const adds = useMemo(() => trending.data?.adds.items ?? [], [trending.data]);

  const drops = useMemo(
    () => trending.data?.drops.items ?? [],
    [trending.data],
  );
  const targets = useMemo(
    () => worthALook(adds, { leagueId }),
    [adds, leagueId],
  );

  const statusOf = useMemo(
    () =>
      buildStatusLookup({
        drops,
        adds,
        waivers: moves,
        teamId: viewing.teamId,
      }),
    [drops, adds, moves, viewing.teamId],
  );

  if (rosters.error) {
    return (
      <Alert variant="destructive">
        <AlertDescription>
          {rosters.error.message ?? "Failed to load rosters"}
        </AlertDescription>
      </Alert>
    );
  }
  if (!rosters.data) {
    return <p className="text-sm text-muted-foreground">Loading rosters…</p>;
  }

  return (
    <div className="space-y-6">
      <MovesUnavailable failed={!!waivers.error} />
      <div className="flex flex-wrap items-end justify-between gap-3">
        <h2 className="text-2xl font-semibold tracking-tight">
          {mine?.team.name ?? "My team"}
        </h2>
        <TeamPicker
          teams={teams}
          value={viewing.teamId}
          onChange={viewing.select}
        />
      </div>
      {mine && (
        <TeamSummary
          provider={provider}
          leagueId={leagueId}
          entry={mine}
          drops={drops}
          targets={targets.length}
        />
      )}
      {mine ? (
        <div className="grid items-start gap-6 lg:grid-cols-5">
          <div className="lg:col-span-3">
            <RosterList players={mine.players} statusOf={statusOf} />
          </div>
          <div className="space-y-6 lg:col-span-2">
            <WorthALook
              items={targets.slice(0, WORTH_A_LOOK_ROWS)}
              leagueId={leagueId}
            />
            <ActivityFeed
              provider={provider}
              leagueId={leagueId}
              viewingTeamId={viewing.teamId}
              teams={teams}
            />
          </div>
        </div>
      ) : (
        <div className="space-y-6">
          <p className="rounded-xl border border-dashed border-border p-6 text-sm text-muted-foreground">
            Pick your team above to see your roster. We do not guess which team
            is yours.
          </p>
          <ActivityFeed
            provider={provider}
            leagueId={leagueId}
            viewingTeamId={null}
            teams={teams}
          />
        </div>
      )}
      <OtherTeams
        title={mine ? "Other teams" : "Teams"}
        teams={entries.filter((e) => e.team.teamId !== viewing.teamId)}
        onView={viewing.select}
      />
    </div>
  );
}
