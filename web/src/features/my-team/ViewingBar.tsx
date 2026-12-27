import type { Ref } from "react";
import { formatRecord } from "@/lib/format";
import type { Team } from "@/types/dtos";

/** Says whose team this is, with the way back. */
export function ViewingBar({
  ref,
  team,
  backLabel,
  onBack,
}: {
  ref: Ref<HTMLDivElement>;
  team: Team;
  backLabel: string;
  onBack: () => void;
}) {
  const record = formatRecord(team);
  return (
    <div
      ref={ref}
      tabIndex={-1}
      className="-mx-1 flex items-center justify-between gap-3 rounded-xl bg-card py-1 pr-1 pl-3.5 md:mx-0"
    >
      <p className="min-w-0 text-[0.9375rem] text-muted-foreground wrap-break-word">
        Viewing <b className="font-semibold text-heading">{team.name}</b>
        {record && `, ${record}`}
      </p>
      <button
        type="button"
        onClick={onBack}
        className="min-h-11 shrink-0 rounded-full bg-secondary px-3.5 text-[0.9375rem] font-semibold text-secondary-foreground"
      >
        {backLabel}
      </button>
    </div>
  );
}
