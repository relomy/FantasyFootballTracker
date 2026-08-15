import { Card } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Skeleton } from "@/components/ui/skeleton";
import type { PlayerDetail, PlayerOwnership } from "@/types/dtos";

// Minimal identity the card can fall back to (e.g. a recents entry) so it never
// renders empty while detail is loading or if the detail request fails.
export type PlayerCardIdentity = {
  fullName: string;
  position?: string;
  nflTeam?: string;
};

type Props = {
  detail: PlayerDetail | null;
  detailLoading: boolean;
  fallback: PlayerCardIdentity | null;
  ownership: PlayerOwnership | null;
  ownershipLoading: boolean;
};

export default function PlayerCard({
  detail,
  detailLoading,
  fallback,
  ownership,
  ownershipLoading,
}: Props) {
  // Prefer full detail; otherwise the passed identity keeps Tier-0 populated.
  const identity: PlayerCardIdentity | null = detail ?? fallback;

  // Only show the skeleton when there is nothing at all to paint yet.
  if (!identity) {
    if (!detailLoading) return null;
    return (
      <Card className="p-4 space-y-3">
        <Skeleton className="h-6 w-1/2" />
        <Skeleton className="h-4 w-1/3" />
        <Skeleton className="h-4 w-2/3" />
      </Card>
    );
  }

  const owned = ownership?.ownerships.filter((o) => o.teamId).length ?? null;
  const total = ownership?.ownerships.length ?? null;

  return (
    <Card className="p-4 space-y-4">
      {/* Tier-0: identity */}
      <div className="flex items-start justify-between gap-4">
        <div>
          <div className="text-xl font-bold">{identity.fullName}</div>
          <div className="mt-1 flex items-center gap-2">
            {identity.position && (
              <Badge variant="secondary">{identity.position}</Badge>
            )}
            {identity.nflTeam && (
              <span className="text-sm text-muted-foreground">
                {identity.nflTeam}
              </span>
            )}
          </div>
        </div>
        <OwnershipSummary
          owned={owned}
          total={total}
          loading={ownershipLoading}
        />
      </div>

      {/* Tier-1: enrichment (only from full detail; "—" until it loads/if absent) */}
      <dl className="grid grid-cols-2 gap-x-6 gap-y-2 sm:grid-cols-4">
        <Field label="Injury" value={detail?.injuryStatus ?? "—"} />
        <Field
          label="Bye week"
          value={detail?.byeWeek != null ? String(detail.byeWeek) : "—"}
        />
        <Field
          label="Age"
          value={detail?.age != null ? String(detail.age) : "—"}
        />
        <Field
          label="Experience"
          value={formatExperience(detail?.yearsExperience)}
        />
      </dl>
    </Card>
  );
}

function OwnershipSummary({
  owned,
  total,
  loading,
}: {
  owned: number | null;
  total: number | null;
  loading: boolean;
}) {
  if (loading && total == null) {
    return <Skeleton className="h-9 w-28" />;
  }
  if (owned == null || total == null) return null;

  return (
    <div className="rounded-lg border border-border/40 bg-card/50 px-3 py-2 text-right">
      <div className="text-lg font-semibold text-emerald-600">
        {owned}/{total}
      </div>
      <div className="text-[11px] uppercase tracking-wide text-muted-foreground">
        leagues owned
      </div>
    </div>
  );
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-[11px] uppercase tracking-wide text-muted-foreground">
        {label}
      </dt>
      <dd className="text-sm font-medium">{value}</dd>
    </div>
  );
}

function formatExperience(years: number | null | undefined): string {
  if (years == null) return "—";
  if (years === 0) return "Rookie";
  return `${years} yr${years === 1 ? "" : "s"}`;
}
