import { AlertTriangle } from "lucide-react";
import type { TrendingSection } from "@/types/dtos";

export function Notice({ message, warn }: { message: string; warn: boolean }) {
  return (
    <div
      className={`mt-3 flex items-center gap-2 rounded-md border p-2 text-xs ${
        warn
          ? "border-attention/50 text-attention"
          : "border-border text-muted-foreground"
      }`}
    >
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
        <Notice
          message={section.message ?? "Signal unavailable."}
          warn={false}
        />
      )}
      {section.isStale && (
        <Notice message={section.message ?? "Showing stale data."} warn />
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
