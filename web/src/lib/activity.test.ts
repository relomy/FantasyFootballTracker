import { describe, expect, it } from "vitest";
import { groupActivityByDay } from "@/lib/activity";
import type { ActivityEntry } from "@/types/dtos";

const NY = "America/New_York";

function entry(id: string, at: string): ActivityEntry {
  return { id, at, type: "drop", status: "complete", moves: [] };
}

describe("groupActivityByDay", () => {
  it("splits entries at local midnight and names each day", () => {
    const days = groupActivityByDay(
      [
        entry("early", "2026-06-11T04:01:00Z"), // Thu 00:01 EDT
        entry("late", "2026-06-11T03:59:00Z"), // Wed 23:59 EDT
      ],
      NY,
    );
    expect(days.map((d) => [d.label, d.entries.map((e) => e.id)])).toEqual([
      ["Thu 11", ["early"]],
      ["Wed 10", ["late"]],
    ]);
  });
});
