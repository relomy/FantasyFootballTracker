import { describe, expect, it } from "vitest";
import { movesSummary } from "./leagueMoves";
import type { ActivityEntry, ActivityType } from "@/types/dtos";

const entry = (
  id: string,
  teams: string[],
  type: ActivityType = "waiverClaim",
): ActivityEntry => ({
  id,
  at: "2026-11-03T12:00:00Z",
  type,
  status: "complete",
  moves: teams.map((teamId) => ({
    kind: "add",
    teamId,
    teamName: `Team ${teamId}`,
    player: {
      playerId: `${id}-${teamId}`,
      fullName: "P",
      position: "WR",
      nflTeam: "SF",
    },
  })),
});

const said = (entries: ActivityEntry[], weeks = 2) => {
  const { name, text } = movesSummary(entries, weeks);
  return `${name ?? ""}${text}`;
};

describe("movesSummary", () => {
  it("names the busiest team, counting a trade once", () => {
    expect(said([entry("1", ["a", "b"], "trade"), entry("2", ["a"])])).toBe(
      "Team a made 2 of the 2 moves in the last two weeks.",
    );
  });

  it("names nobody on a tie or with one move", () => {
    expect(said([entry("1", ["a"]), entry("2", ["b"])])).toBe(
      "2 moves in the last two weeks.",
    );
    expect(said([entry("1", ["a"])])).toBe("1 move in the last two weeks.");
  });

  it("credits no team with a commissioner move", () => {
    expect(
      said([
        entry("1", ["a"], "commissioner"),
        entry("2", ["a"], "commissioner"),
      ]),
    ).toBe("2 moves in the last two weeks.");
  });

  it("reads the period from the weeks asked for", () => {
    expect(said([], 4)).toBe("No moves in the last 4 weeks.");
    expect(said([], 1)).toBe("No moves in the last week.");
  });
});
