import type { Team } from "@/types/dtos";

/** Labelled "Viewing as" picker. Empty value means nothing is selected. */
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
    <div className="flex items-center gap-2 rounded-lg border border-border bg-card py-1 pl-3 pr-2 text-sm">
      <label htmlFor="viewing-as" className="text-xs text-muted-foreground">
        Viewing as
      </label>
      <select
        id="viewing-as"
        value={value ?? ""}
        onChange={(e) => e.target.value && onChange(e.target.value)}
        className="max-w-56 truncate rounded-md bg-transparent py-1 font-medium focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        <option value="" disabled>
          Pick your team…
        </option>
        {teams.map((t) => (
          <option key={t.teamId} value={t.teamId}>
            {t.name} ({t.owner})
          </option>
        ))}
      </select>
    </div>
  );
}
