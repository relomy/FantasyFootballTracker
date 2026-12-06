import { ChevronDown } from "lucide-react";
import type { Team } from "@/types/dtos";

/**
 * Labelled "Viewing as" picker: a styled pill around a real native select, so it
 * stays keyboard/screen-reader accessible. Empty value means nothing is selected.
 */
export function TeamPicker({
  teams,
  value,
  onChange,
}: {
  teams: Team[];
  value: string | null;
  onChange: (teamId: string) => void;
}) {
  return (
    <div className="relative flex max-w-full items-center gap-2 rounded-lg border border-border bg-card py-1 pl-3 pr-2 text-sm focus-within:ring-2 focus-within:ring-ring pointer-coarse:py-0">
      <label
        htmlFor="viewing-as"
        className="shrink-0 text-xs text-muted-foreground"
      >
        Viewing as
      </label>
      <select
        id="viewing-as"
        value={value ?? ""}
        onChange={(e) => e.target.value && onChange(e.target.value)}
        className="min-w-0 max-w-56 cursor-pointer appearance-none truncate bg-transparent py-1 pr-5 font-medium focus-visible:outline-none"
      >
        <option value="" disabled>
          Pick your team…
        </option>
        {teams.map((t) => (
          <option key={t.teamId} value={t.teamId}>
            {t.name}
          </option>
        ))}
      </select>
      <ChevronDown
        aria-hidden="true"
        className="pointer-events-none absolute right-2 size-4 text-muted-foreground"
      />
    </div>
  );
}
