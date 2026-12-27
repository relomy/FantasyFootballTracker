import { compact } from "@/lib/format";

export type Delta = { count: number; dir: "add" | "drop" };

/** Trending add/drop count; the 24h window is stated in the tooltip. */
export function DeltaTag({ delta }: { delta?: Delta }) {
  if (!delta) return null;
  const add = delta.dir === "add";
  return (
    <span
      title="Sleeper adds/drops, last 24h"
      className={`text-xs font-semibold ${add ? "text-being-added" : "text-being-dropped"}`}
    >
      {add ? "+" : "−"}
      {compact(delta.count)}
    </span>
  );
}
