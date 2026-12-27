import { UnderlineTabs } from "@/components/UnderlineTabs";
import type { MarketView } from "./useMarketState";

const TABS: { value: MarketView; label: string }[] = [
  { value: "waiverRanks", label: "Waiver ranks" },
  { value: "add", label: "Rising" },
  { value: "drop", label: "Falling" },
];

/** Market's underlined tab strip. */
export function MarketTabs({
  value,
  onChange,
}: {
  value: MarketView;
  onChange: (value: MarketView) => void;
}) {
  return (
    <UnderlineTabs
      label="View"
      options={TABS}
      value={value}
      onChange={onChange}
      className="mt-3"
    />
  );
}
