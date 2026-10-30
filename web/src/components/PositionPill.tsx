import { hueColor } from "@/lib/leagueMeta";

const HUE: Record<string, number> = {
  QB: 350,
  RB: 150,
  WR: 215,
  TE: 35,
  K: 280,
  DEF: 190,
};
const FALLBACK_HUE = 260;

/** Position badge with a per-position tint; the text is always shown. */
export function PositionPill({ position }: { position: string }) {
  const hue = HUE[position] ?? FALLBACK_HUE;
  return (
    <span
      className="inline-flex items-center rounded px-1.5 py-0.5 text-[11px] font-semibold text-foreground"
      style={{ backgroundColor: hueColor(hue, 0.18) }}
    >
      {position}
    </span>
  );
}
