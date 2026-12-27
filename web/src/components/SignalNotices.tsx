import { CouldntCheck } from "@/components/CouldntCheck";
import { AlertTriangle } from "lucide-react";
import type { TrendingSection } from "@/types/dtos";

export function Notice({ message }: { message: string }) {
  return (
    <CouldntCheck className="mt-3 flex items-center gap-2 rounded-md p-2 text-xs">
      <AlertTriangle className="h-3.5 w-3.5" />
      {message}
    </CouldntCheck>
  );
}

/** Degraded-signal messages for one trending section (unavailable, stale, partial). */
export function SignalNotices({ section }: { section: TrendingSection }) {
  return (
    <>
      {section.isUnavailable && (
        <Notice message={section.message ?? "Signal unavailable."} />
      )}
      {section.isStale && (
        <Notice message={section.message ?? "Showing stale data."} />
      )}
      {section.isPartial && (
        <Notice
          message={`Left out ${section.omittedCount} ${section.omittedCount === 1 ? "player" : "players"} we couldn't identify.`}
        />
      )}
    </>
  );
}
