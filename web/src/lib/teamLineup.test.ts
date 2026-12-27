import { describe, expect, it } from "vitest";
import { benchNames, teamLineup } from "./teamLineup";
import type { RosterPlayer, RosterSlot } from "@/types/dtos";

const p = (
  fullName: string,
  position: string,
  slot?: RosterSlot,
  injury: string | null = null,
): RosterPlayer => ({
  playerId: fullName,
  fullName,
  position,
  nflTeam: "SF",
  slot,
  injuryStatus: { state: "known", value: injury },
});

const names = (ps: RosterPlayer[]) => ps.map((x) => x.fullName);

describe("teamLineup", () => {
  const lineup = teamLineup([
    p("Wes Catcher", "WR", "starter"),
    p("Zed Passer", "QB", "starter"),
    p("Abe Hurt", "WR", "starter", "O"),
    p("Ben Bench", "WR", "bench"),
    p("Cy Reserve", "TE", "reserve"),
    p("Di Unknown", "RB", "unknown"),
    p("Ed Absent", "RB"),
    p("Flo Punter", "P", "starter"),
  ]);

  it("groups starters and bench by position, QB first, then anything else", () => {
    expect(lineup.positions.map((x) => x.position)).toEqual([
      "QB",
      "WR",
      "Other",
    ]);
    expect(names(lineup.positions[1]?.bench ?? [])).toEqual(["Ben Bench"]);
  });

  it("puts starters who can't play after the others", () => {
    expect(names(lineup.positions[1]?.starters ?? [])).toEqual([
      "Wes Catcher",
      "Abe Hurt",
    ]);
  });

  it("keeps IR spots and unknown slots out of starters and bench", () => {
    expect(names(lineup.reserve)).toEqual(["Cy Reserve"]);
    expect(names(lineup.unknown)).toEqual(["Di Unknown", "Ed Absent"]);
  });
});

const short = (...all: string[]) =>
  benchNames(all.map((n) => p(n, "WR"))).map((x) => x.name);

describe("benchNames", () => {
  it("drops the first name and any suffix, keeping two-word surnames", () => {
    expect(
      short("Kim Pat Jr.", "Amon St. Vale", "Ray Marsh III", "Cher"),
    ).toEqual(["Pat", "St. Vale", "Marsh", "Cher"]);
  });

  it("names a defence by its nickname", () => {
    expect(
      benchNames([p("Kansas City Chiefs", "DEF")]).map((x) => x.name),
    ).toEqual(["Chiefs"]);
  });

  it("keeps full names when two would read the same", () => {
    expect(short("Jo Allen", "Bo Allen", "Al Mason")).toEqual([
      "Jo Allen",
      "Bo Allen",
      "Mason",
    ]);
  });
});
