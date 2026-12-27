import type { MarketView } from "./useMarketState";

const TABS: { value: MarketView; label: string }[] = [
  { value: "waiverRanks", label: "Waiver ranks" },
  { value: "add", label: "Rising" },
  { value: "drop", label: "Falling" },
];

/** Market's underlined tab strip: equal widths on a phone, natural ones from tablet up. */
export function MarketTabs({
  value,
  onChange,
}: {
  value: MarketView;
  onChange: (value: MarketView) => void;
}) {
  return (
    <div
      role="group"
      aria-label="View"
      className="mt-3 grid grid-cols-3 border-b border-border md:flex"
    >
      {TABS.map((t) => (
        <button
          key={t.value}
          type="button"
          aria-pressed={t.value === value}
          onClick={() => onChange(t.value)}
          className={`-mb-px min-h-[46px] border-b-[3px] font-semibold md:px-[22px] ${
            t.value === value
              ? "border-foreground text-heading"
              : "border-transparent text-muted-foreground"
          }`}
        >
          {t.label}
        </button>
      ))}
    </div>
  );
}
