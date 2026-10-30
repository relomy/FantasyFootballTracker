import { DERIVED_NOTE, type PlayerStatus } from "@/lib/crossReference";

const TONE: Record<PlayerStatus["tone"], string> = {
  good: "bg-positive/15 text-positive",
  warn: "bg-attention/15 text-attention",
  muted: "bg-muted text-muted-foreground",
};

/** Derived player status; the tooltip states it is inferred, not an API field. */
export function StatusPill({ status }: { status: PlayerStatus }) {
  return (
    <span
      title={DERIVED_NOTE}
      className={`inline-flex items-center rounded-full px-2 py-0.5 text-[11px] font-medium ${TONE[status.tone]}`}
    >
      {status.label}
    </span>
  );
}
