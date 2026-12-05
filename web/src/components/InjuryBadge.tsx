import { injuryOf, type InjurySeverity } from "@/lib/injury";

const TONE: Record<InjurySeverity, string> = {
  warn: "bg-attention/15 text-attention",
  serious: "bg-serious/15 text-serious",
};

/** Compact injury code (Q, O, IR…) tinted by severity; nothing for a healthy player. */
export function InjuryBadge({ status }: { status?: string | null }) {
  const injury = injuryOf(status);
  if (!injury) return null;
  return (
    <span
      role="img"
      aria-label={`Injury: ${injury.label}`}
      title={injury.label}
      className={`inline-flex shrink-0 items-center whitespace-nowrap rounded px-1 py-0.5 text-[10px] font-semibold leading-none ${TONE[injury.severity]}`}
    >
      {injury.code}
    </span>
  );
}
