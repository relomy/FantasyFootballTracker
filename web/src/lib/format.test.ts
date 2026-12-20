import { describe, expect, it } from "vitest";
import { compact, formatPointsFor, groupByPos } from "./format";

const p = (playerId: string, fullName: string, position: string) => ({
  playerId,
  fullName,
  position,
  nflTeam: "XYZ",
});

describe("compact", () => {
  it.each([
    [0, "0"],
    [999, "999"],
    [1000, "1k"],
    [12_400, "12k"],
    [1_500_000, "1.5M"],
  ])("formats %i as %s", (n, out) => expect(compact(n)).toBe(out));
});

describe("groupByPos", () => {
  it("orders groups QB..DEF, sorts names, and puts unknown positions in Other", () => {
    const groups = groupByPos([
      p("1", "Zed", "WR"),
      p("2", "Amy", "WR"),
      p("3", "Bo", "QB"),
      p("4", "Cy", "LB"),
    ]);
    expect(groups.map(([pos]) => pos)).toEqual(["QB", "WR", "Other"]);
    expect(groups[1]?.[1].map((x) => x.fullName)).toEqual(["Amy", "Zed"]);
  });

  it("omits empty groups", () => {
    expect(groupByPos([])).toEqual([]);
  });
});

describe("formatPointsFor", () => {
  it("shows a small negative total as 0, never -0", () => {
    expect(formatPointsFor(-0.3)).toBe("0 pts");
  });
});
