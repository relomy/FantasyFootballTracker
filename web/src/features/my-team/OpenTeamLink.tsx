import { ExternalLink } from "lucide-react";
import { teamLink } from "@/lib/leagueLinks";
import { providerName } from "@/lib/providerName";

/** Your own team's page at the provider. */
export function OpenTeamLink({
  provider,
  leagueId,
  teamId,
}: {
  provider: string;
  leagueId: string;
  teamId: string;
}) {
  return (
    <a
      href={teamLink({ provider, leagueId }, teamId)}
      target="_blank"
      rel="noreferrer"
      className="inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-full bg-secondary px-3.5 text-[0.9375rem] font-semibold whitespace-nowrap text-secondary-foreground"
    >
      Open in {providerName(provider)}
      <ExternalLink aria-hidden="true" className="size-[13px]" />
    </a>
  );
}
