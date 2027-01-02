import type { ReactNode } from "react";

/** What was said from stale ranks: the dashed outline and the words, never colour alone. */
export function StaleMark({ children }: { children: ReactNode }) {
  return (
    <span className="inline-block rounded border border-dashed border-unchecked px-1">
      {children} (may be out of date)
    </span>
  );
}
