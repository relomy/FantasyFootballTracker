import { AlertTriangle } from "lucide-react";
import type { TrendingSection } from "@/types/dtos";

export function Notice({ message }: { message: string }) {
  return (
    <div className="mt-3 flex items-center gap-2 rounded-md border border-dashed border-unchecked p-2 text-xs">
      <AlertTriangle className="h-3.5 w-3.5" />
      {message}
    </div>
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
        <p className="mt-3 text-xs text-muted-foreground">
          {section.omittedCount} result(s) omitted because canonical details
          were unavailable.
        </p>
      )}
    </>
  );
}
