import { useState } from "react";
import ThemeToggle from "@/components/ThemeToggle";
import { DEFAULT_PANEL, otherPanelOf } from "@/lib/expertPanels";
import { useWaiverRanks } from "@/queries/waiverRanks";
import type { WaiverRanks } from "@/types/dtos";

const weekOf = (data: WaiverRanks | undefined) =>
  data && "week" in data ? data.week : undefined;

// The NFL week as the Expert panels' ranks name it; undefined when neither does.
function useNflWeek() {
  const first = useWaiverRanks(DEFAULT_PANEL).data;
  const second = useWaiverRanks(otherPanelOf(DEFAULT_PANEL)).data;
  return weekOf(first) ?? weekOf(second);
}

/** The NFL week and today's date; on phones the theme menu ends the line. */
export function TopLine() {
  const week = useNflWeek();
  const [today] = useState(() => new Date());
  const date = today.toLocaleDateString("en-US", {
    weekday: "long",
    month: "short",
    day: "numeric",
  });
  return (
    <div className="flex items-center justify-between gap-3 px-4 text-sm text-muted-foreground">
      <p className="md:flex md:flex-1 md:justify-between">
        {week !== undefined && (
          <>
            <span>{`Week ${week}`}</span>
            <span className="md:hidden">, </span>
          </>
        )}
        <span className="md:ml-auto">{date}</span>
      </p>
      <ThemeToggle className="md:hidden" />
    </div>
  );
}
