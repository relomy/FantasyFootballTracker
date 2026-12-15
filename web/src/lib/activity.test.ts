import { describe, expect, it } from "vitest";
import { formatActivityTime, groupActivityByDay } from "@/lib/activity";
import type { ActivityEntry } from "@/types/dtos";

const NY = "America/New_York";

function entry(id: string, at: string): ActivityEntry {
  return { id, at, type: "drop", status: "complete", moves: [] };
}

function labels(entries: ActivityEntry[], now: string): string[] {
  return groupActivityByDay(entries, new Date(now), NY).map((d) => d.label);
}

describe("groupActivityByDay", () => {
  it("labels Yesterday after a 23-hour spring-forward day", () => {
    // Sun 2026-03-08 is 23h in New York. Now is Mon 00:30 EDT.
    const labelled = labels(
      [
        entry("a", "2026-03-09T04:10:00Z"), // Mon 00:10 EDT
        entry("b", "2026-03-08T12:00:00Z"), // Sun 08:00 EDT
        entry("c", "2026-03-07T12:00:00Z"), // Sat
      ],
      "2026-03-09T04:30:00Z",
    );
    expect(labelled).toEqual(["Today", "Yesterday", "Sat Mar 7"]);
  });

  it("labels Yesterday late on the day after a 25-hour fall-back day", () => {
    // Sun 2026-11-01 is 25h in New York. Now is Sun 23:30 EST; Yesterday is Sat Oct 31.
    const labelled = labels(
      [
        entry("a", "2026-11-02T03:00:00Z"), // Sun 22:00 EST
        entry("b", "2026-11-01T03:00:00Z"), // Sat 23:00 EDT
        entry("c", "2026-10-31T20:00:00Z"), // Sat 16:00 EDT
      ],
      "2026-11-02T04:30:00Z",
    );
    expect(labelled).toEqual(["Today", "Yesterday"]);
  });

  it("splits entries at local midnight", () => {
    const days = groupActivityByDay(
      [
        entry("early", "2026-06-11T04:01:00Z"), // Thu 00:01 EDT
        entry("late", "2026-06-11T03:59:00Z"), // Wed 23:59 EDT
      ],
      new Date("2026-06-11T16:00:00Z"),
      NY,
    );
    expect(days.map((d) => [d.label, d.entries.map((e) => e.id)])).toEqual([
      ["Today", ["early"]],
      ["Yesterday", ["late"]],
    ]);
  });
});

describe("formatActivityTime", () => {
  it("renders a zero-padded 24-hour clock", () => {
    expect(formatActivityTime("2026-12-05T12:19:00Z", NY)).toBe("07:19");
    expect(formatActivityTime("2026-12-05T20:42:00Z", NY)).toBe("15:42");
  });

  it("renders midnight as 00:00, not 24:00", () => {
    expect(formatActivityTime("2026-12-05T05:00:00Z", NY)).toBe("00:00");
  });
});
