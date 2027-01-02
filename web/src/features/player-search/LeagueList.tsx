import { ExternalLink } from "lucide-react";
import { dropHintText } from "@/features/player-details/dropHintText";
import { StaleStillRanked } from "@/features/player-details/StaleStillRanked";
import { useDropHint } from "@/features/player-details/useDropHint";
import {
  useOwnershipStandings,
  type Standing,
} from "@/features/standing/useStandings";
import { useMyTeams } from "@/features/standing/useMyTeams";
import { addPlayersLink, teamLink } from "@/lib/leagueLinks";
import { leagueKey } from "@/lib/leagueMeta";
import { isAvailable } from "@/lib/ownershipStates";
import { providerName } from "@/lib/providerName";
import type { ConfiguredLeague } from "@/types/dtos";
import { leagueRowStatus } from "./leagueRowStatus";
import { PageSection } from "./PageSection";

const BUTTON =
  "inline-flex min-h-11 flex-none items-center gap-[7px] whitespace-nowrap rounded-full bg-secondary px-3.5 text-[14.5px] font-semibold text-secondary-foreground";

// Mounted only where the player can be added, so nothing is read for one who can't.
function ToFit({ league }: { league: ConfiguredLeague }) {
  const hint = useDropHint(league);
  const text = hint && dropHintText(hint);
  if (!text) return null;
  return (
    <p className="text-sm text-muted-foreground">
      {text.charAt(0).toUpperCase() + text.slice(1)}
      <StaleStillRanked hint={hint} />
    </p>
  );
}

function ProviderLink({
  league,
  href,
}: {
  league: ConfiguredLeague;
  href: string;
}) {
  const app = providerName(league.provider);
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      aria-label={`${app}: open ${league.name}`}
      className={BUTTON}
    >
      {app}
      <ExternalLink aria-hidden="true" className="size-[13px]" />
    </a>
  );
}

type RowProps = Standing & {
  league: ConfiguredLeague;
  position: string;
  teamId: string | null | undefined;
  onRetry: () => void;
};

function Action({ league, state, teamId, onRetry }: RowProps) {
  if (!state) return null;
  if (isAvailable(state.state))
    return <ProviderLink league={league} href={addPlayersLink(league)} />;
  if (state.state === "mine" && teamId)
    return <ProviderLink league={league} href={teamLink(league, teamId)} />;
  if (state.state !== "unknown") return null;
  return (
    <button
      onClick={onRetry}
      aria-label={`Try again: ${league.name}`}
      className={BUTTON}
    >
      Try again
    </button>
  );
}

function Status({ state, mineUnchecked, position }: RowProps) {
  if (!state)
    return (
      <p className="mt-1 h-4 w-32 animate-pulse rounded-md bg-muted">
        <span className="sr-only">Checking…</span>
      </p>
    );
  const { text, tone } = leagueRowStatus({ state, mineUnchecked }, position);
  return (
    <p className="text-sm leading-snug">
      <span className={tone}>{text}</span>
    </p>
  );
}

function Row(props: RowProps) {
  const { league, state } = props;
  return (
    <li className="flex min-h-[62px] items-center gap-3 border-t border-border py-[11px] first:border-0">
      <div className="min-w-0 flex-1">
        <p className="text-[15.5px] font-semibold leading-snug text-heading">
          {league.name}
        </p>
        <Status {...props} />
        {state && isAvailable(state.state) && <ToFit league={league} />}
      </div>
      <Action {...props} />
    </li>
  );
}

/** Where the player stands in every configured league, each row loading and failing alone. */
export function LeagueList({
  playerId,
  position,
  leagues,
}: {
  playerId: string;
  position: string;
  leagues: ConfiguredLeague[];
}) {
  const { standingOf, retry } = useOwnershipStandings(leagues, [playerId]);
  const { teamIds } = useMyTeams(leagues);
  return (
    <PageSection title="In your leagues">
      <ul className="border-t border-border">
        {leagues.map((league) => {
          const key = leagueKey(league.provider, league.leagueId);
          return (
            <Row
              key={key}
              league={league}
              position={position}
              teamId={teamIds.get(key)}
              onRetry={() => retry(playerId)}
              {...standingOf(playerId, league)}
            />
          );
        })}
      </ul>
    </PageSection>
  );
}
