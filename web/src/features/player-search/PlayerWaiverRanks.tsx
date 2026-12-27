import { ExternalLink } from "lucide-react";
import { ExpertRanksLine } from "@/features/player-details/ExpertRanksLine";
import { useExpertRanks } from "@/features/player-details/useExpertRanks";
import { EXPERT_PANELS } from "@/lib/expertPanels";
import { suggestedBidText } from "@/lib/faab";
import type { ExpertPanel, WaiverRankEntry } from "@/types/dtos";
import { PageSection } from "./PageSection";

// What one panel says beyond its rank; nothing when it says nothing.
function Panel({
  panel,
  label,
  entry,
}: {
  panel: ExpertPanel;
  label: string;
  entry: WaiverRankEntry;
}) {
  const faab = suggestedBidText(panel, entry.faabRange);
  const { expertNote: note, playerPageUrl: page } = entry;
  if (!faab && !note && !page) return null;
  return (
    <div className="mt-3 border-t border-border pt-3">
      <h4 className="text-[13.5px] font-semibold text-muted-foreground">
        {label}
      </h4>
      {faab && <p className="text-[14.5px] text-muted-foreground">{faab}</p>}
      {note && <p className="mt-1 text-[15px] leading-relaxed">{note}</p>}
      {page && (
        <a
          href={page}
          target="_blank"
          rel="noreferrer"
          className="inline-flex min-h-11 items-center gap-1.5 text-[13.5px] text-muted-foreground underline"
        >
          {`${label} page`}
          <ExternalLink aria-hidden="true" className="size-3" />
        </a>
      )}
    </div>
  );
}

export function PlayerWaiverRanks({
  player,
}: {
  player: { playerId: string; position: string };
}) {
  const ranks = useExpertRanks(player);
  return (
    <PageSection title="Waiver ranks">
      <p className="text-[15px]">
        <ExpertRanksLine player={player} />
      </p>
      {EXPERT_PANELS.map(({ value, label }) => {
        const rank = ranks[value];
        return rank.state === "ranked" ? (
          <Panel key={value} panel={value} label={label} entry={rank.entry} />
        ) : null;
      })}
    </PageSection>
  );
}
