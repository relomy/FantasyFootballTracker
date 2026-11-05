import { SearchX } from "lucide-react";

export function NoResults({
  query,
  onClear,
}: {
  query: string;
  onClear: () => void;
}) {
  return (
    <div className="flex flex-col items-center rounded-xl border border-border bg-card px-6 py-10 text-center">
      <span className="mb-3 inline-flex size-11 items-center justify-center rounded-full bg-muted">
        <SearchX size={20} className="text-muted-foreground" />
      </span>
      <p className="font-medium">No players match “{query}”</p>
      <p className="mt-1 max-w-xs text-sm text-muted-foreground">
        Check the spelling, or try just a last name. Search covers active NFL
        players and team defenses.
      </p>
      <button
        onClick={onClear}
        className="mt-4 rounded-lg bg-primary px-3.5 py-1.5 text-sm font-medium text-primary-foreground"
      >
        Clear search
      </button>
    </div>
  );
}
