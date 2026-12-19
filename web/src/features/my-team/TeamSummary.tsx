import { useMatchupQuery } from "@/queries/matchup";
import type { TeamWithPlayers, TrendingPlayer } from "@/types/dtos";
import { MatchupCard } from "./MatchupCard";
import { StatCards } from "./StatCards";

/** The Viewing as team's header: this week's opponent above its headline numbers. */
export function TeamSummary({
  provider,
  leagueId,
  entry,
  drops,
  targets,
}: {
  provider: string;
  leagueId: string;
  entry: TeamWithPlayers;
  drops: TrendingPlayer[];
  targets: number;
}) {
  const matchup = useMatchupQuery(provider, leagueId, entry.team.teamId);
  return (
    <div className="space-y-6">
      <MatchupCard
        matchup={matchup.data}
        error={matchup.error?.message ?? null}
      />
      <StatCards entry={entry} drops={drops} targets={targets} />
    </div>
  );
}
