import { Search, X } from "lucide-react";

export function SearchBox({
  value,
  onChange,
}: {
  value: string;
  onChange: (v: string) => void;
}) {
  return (
    <div className="flex items-center gap-2 rounded-xl border border-border bg-card px-3.5 py-2.5 focus-within:ring-2 focus-within:ring-ring pointer-coarse:gap-2.5 pointer-coarse:py-0">
      <Search size={18} className="shrink-0 text-muted-foreground" />
      <input
        role="searchbox"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder="Search any NFL player"
        aria-label="Search players"
        className="min-w-0 flex-1 bg-transparent text-base outline-none focus-visible:ring-0 focus-visible:ring-offset-0 placeholder:text-muted-foreground"
      />
      {value && (
        <button
          onClick={() => onChange("")}
          aria-label="Clear search"
          className="rounded-md p-1 text-muted-foreground hover:bg-muted"
        >
          <X size={16} />
        </button>
      )}
    </div>
  );
}
