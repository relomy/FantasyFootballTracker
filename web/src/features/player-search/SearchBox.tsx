import { Search, X } from "lucide-react";

export function SearchBox({
  value,
  onChange,
}: {
  value: string;
  onChange: (v: string) => void;
}) {
  return (
    <div className="relative">
      <Search
        size={20}
        className="pointer-events-none absolute left-3.5 top-[15px] text-muted-foreground"
      />
      <input
        role="searchbox"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder="Search players"
        aria-label="Search players"
        className="h-[50px] w-full rounded-[14px] border-[1.5px] border-input bg-card pl-11 pr-13 text-[17px] font-medium text-heading placeholder:text-muted-foreground"
      />
      {value && (
        <button
          onClick={() => onChange("")}
          aria-label="Clear search"
          className="absolute right-[3px] top-[3px] flex size-11 items-center justify-center rounded-lg text-muted-foreground hover:bg-muted"
        >
          <X size={20} />
        </button>
      )}
    </div>
  );
}
