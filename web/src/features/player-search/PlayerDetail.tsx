import { ArrowLeft } from "lucide-react";
import { PositionPill } from "@/components/PositionPill";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { injuryOf } from "@/lib/injury";
import type { LeagueMetaMap } from "@/lib/leagueMeta";
import {
  availableCount,
  countedCount,
  leagueState,
} from "@/lib/ownershipStates";
import { useGetOwnership, useGetPlayer } from "@/queries/playerSearch";
import type {
  ByeReason,
  Checked,
  ConfiguredLeague,
  PlayerDetail as Detail,
} from "@/types/dtos";
import { DeltaTag, type Delta } from "./DeltaTag";
import { LeagueRows } from "./LeagueRows";
import { RecentMoves } from "./RecentMoves";
import { useViewingAsTeams } from "@/features/standing/useViewingAsTeams";

function experience(years: number | null | undefined): string {
  if (years == null) return "—";
  if (years === 0) return "Rookie";
  return `${years} yr${years === 1 ? "" : "s"}`;
}

const text = (v: number | null | undefined) => (v == null ? "—" : String(v));

const injuryText = (code: string | null | undefined) =>
  injuryOf(code)?.label ?? "None reported";

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
        {label}
      </dt>
      <dd className="mt-0.5 text-sm font-medium">{value}</dd>
    </div>
  );
}

/** "Bye N" beside the team; "Couldn't check: <reason>" when unknown; nothing for no bye week. */
function ByeWeek({ p }: { p?: Detail }) {
  if (!p?.byeWeek) return null;
  return <ByeText bye={p.byeWeek} />;
}

function ByeText({ bye }: { bye: Checked<number | null, ByeReason> }) {
  if (bye.state === "unknown")
    return (
      <span className="text-sm text-muted-foreground">
        Couldn't check: {BYE_REASON_LABEL[bye.reason]}
      </span>
    );
  return bye.value == null ? null : (
    <span className="text-sm text-muted-foreground">
      <span aria-hidden="true">Bye {bye.value}</span>
      <span className="sr-only">Bye week {bye.value}</span>
    </span>
  );
}

function Identity({ p, delta }: { p?: Detail; delta?: Delta }) {
  return (
    <div className="flex items-start justify-between gap-4">
      <div className="min-w-0">
        <div className="flex items-center gap-2">
          {p && <PositionPill position={p.position} />}
          <span className="text-sm text-muted-foreground">{p?.nflTeam}</span>
          <ByeWeek p={p} />
        </div>
        <h2 className="mt-1.5 text-2xl font-semibold tracking-tight">
          {p?.fullName ?? "…"}
        </h2>
      </div>
      <DeltaTag delta={delta} />
    </div>
  );
}

type Props = {
  playerId: string;
  delta?: Delta;
  leagues: ConfiguredLeague[];
  meta: LeagueMetaMap;
  onBack: () => void;
};

export function PlayerDetail({
  playerId,
  delta,
  leagues,
  meta,
  onBack,
}: Props) {
  const { data: p } = useGetPlayer(playerId);
  const own = useGetOwnership(playerId);
  const { teams } = useViewingAsTeams(leagues);
  const rows = leagues.map((league) => ({
    league,
    state: leagueState(league, own.data, teams),
  }));
  const states = rows.map((r) => r.state);
  const available = availableCount(states);
  // A league with no roster slot for the player is left out of the count (GLOSSARY.md).
  const counted = countedCount(states);
  const mine = states.filter((s) => s.state === "mine").length;
  return (
    <div className="space-y-4">
      <button
        onClick={onBack}
        className="inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:underline lg:hidden"
      >
        <ArrowLeft size={16} /> Back to search
      </button>

      <section className="rounded-xl border border-border bg-card p-5">
        <Identity p={p} delta={delta} />
        <dl className="mt-5 grid grid-cols-2 gap-4 border-t border-border pt-4 sm:grid-cols-3">
          <Field label="Injury" value={injuryText(p?.injuryStatus)} />
          <Field label="Age" value={text(p?.age)} />
          <Field label="Experience" value={experience(p?.yearsExperience)} />
        </dl>
      </section>

      <section className="rounded-xl border border-border bg-card p-5">
        <div className="mb-1 flex items-baseline justify-between gap-3">
          <h3 className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
            In your leagues
          </h3>
          {own.data && (
            <span className="text-xs text-muted-foreground">
              {mine > 0 ? `On your roster in ${mine} · ` : ""}
              {available > 0
                ? `Available in ${available} of ${counted}`
                : "Not available in any league"}
            </span>
          )}
        </div>
        <LeagueRows rows={rows} meta={meta} loading={own.isLoading} />
        {own.isError && (
          <p className="text-sm text-foreground">Could not load ownership.</p>
        )}
      </section>

      <RecentMoves playerId={playerId} leagues={leagues} />
    </div>
  );
}
