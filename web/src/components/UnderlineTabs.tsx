import { cn } from "@/lib/utils";

/** An underlined tab strip: equal widths on a phone, natural ones from tablet up. */
export function UnderlineTabs<T extends string>({
  options,
  value,
  onChange,
  label,
  className,
}: {
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
  label: string;
  className?: string;
}) {
  return (
    <div
      role="group"
      aria-label={label}
      className={cn(
        "grid border-b border-border md:flex",
        // Four tabs fit a phone only at their natural widths.
        options.length > 3 ? "grid-cols-[repeat(4,auto)]" : "grid-cols-3",
        className,
      )}
    >
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          aria-pressed={o.value === value}
          onClick={() => onChange(o.value)}
          className={`-mb-px min-h-[46px] border-b-[3px] font-semibold md:px-[22px] ${
            o.value === value
              ? "border-foreground text-heading"
              : "border-transparent text-muted-foreground"
          }`}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}
