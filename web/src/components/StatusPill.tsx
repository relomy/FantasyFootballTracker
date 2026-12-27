import { DERIVED_NOTE, type PlayerStatus } from "@/lib/crossReference";

const TONE: Record<PlayerStatus["tone"], string> = {
  added: "border border-being-added text-being-added",
  dropped: "border border-being-dropped text-being-dropped",
  muted: "",
};

const PILL =
  "inline-flex items-center whitespace-nowrap rounded-full px-2 py-0.5 font-medium";

/**
 * Derived player status; the tooltip states it is inferred, not an API field.
 * Only notable (non-muted) statuses are pills; the neutral one is quiet text.
 */
export function StatusPill({ status }: { status: PlayerStatus }) {
  const notable = status.tone !== "muted";
  return (
    <span
      title={DERIVED_NOTE}
      className={
        notable
          ? `${PILL} text-[11px] ${TONE[status.tone]}`
          : "text-xs text-muted-foreground"
      }
    >
      {status.label}
    </span>
  );
}
