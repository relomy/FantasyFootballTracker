import { describe, expect, it } from "vitest";
import { standings } from "./standings";
import type { Team } from "@/types/dtos";

const team = (
  teamId: string,
  wins: number | null,
  losses: number | null,
  pointsFor: number | null,
  ties: number | null = 0,
): Team => ({
  teamId,
  name: `Team ${teamId}`,
  owner: "o",
  ownedByMe: false,
  wins,
  losses,
  ties,
  pointsFor,
});

const said = (teams: Team[], mine: string | null = null) => {
  const { say } = standings(teams, mine);
  return say && `${say.name ?? ""}${say.text}`;
};

describe("standings order", () => {
  it("orders by wins, then ties, then points, with no record last", () => {
    const { rows } = standings(
      [
        team("none", null, null, 900),
        team("few", 4, 9, 2000),
        team("low", 8, 5, 100),
        team("tie", 8, 4, 50, 1),
        team("high", 8, 5, 300),
      ],
      null,
    );
    expect(rows.map((r) => [r.team.teamId, r.position])).toEqual([
      ["tie", 1],
      ["high", 2],
      ["low", 3],
      ["few", 4],
      ["none", null],
    ]);
  });

  it("writes records, whole points and each bar against the highest", () => {
    const { rows } = standings(
      [
        team("a", 8, 5, 2000.5, 1),
        team("b", 7, 7, 0),
        team("c", null, null, null),
      ],
      null,
    );
    expect(rows.map((r) => [r.record, r.points, r.share])).toEqual([
      ["8–5–1", "2,001", 1],
      ["7–7", "0", 0],
      [null, null, null],
    ]);
  });
});

describe("the sentence above standings", () => {
  const league = [
    team("a", 9, 1, 800),
    team("b", 8, 2, 700),
    team("c", 7, 3, 999),
    team("me", 2, 8, 750),
  ];

  it("says where the top scorer and you sit", () => {
    expect(said(league, "me")).toBe(
      "Team c scored the most but sits 3rd. You're 4th by record and 3rd by points.",
    );
  });

  it("leaves you out with no team picked", () => {
    expect(said(league)).toBe("Team c scored the most but sits 3rd.");
  });

  it("speaks to you when you scored the most", () => {
    expect(said(league, "c")).toBe("You scored the most but sit 3rd.");
  });

  it("says one thing when the top scorer is also first", () => {
    const top = [team("a", 9, 1, 999), team("me", 2, 8, 750)];
    expect(said(top)).toBe("Team a leads on record and points.");
    expect(said(top, "a")).toBe("You lead on record and points.");
    expect(said(top, "me")).toBe(
      "Team a leads on record and points. You're 2nd by record and points.",
    );
  });

  it("treats both teams level on the best record as leading", () => {
    const level = [team("a", 9, 1, 999), team("me", 9, 1, 500)];
    expect(said(level, "me")).toBe(
      "Team a leads on record and points. You're 2nd by points.",
    );
  });

  it("leaves out a part that is tied for the lead or missing", () => {
    const tied = [team("a", 9, 1, 999), team("b", 8, 2, 999)];
    expect(said(tied)).toBeNull();
    expect(said(tied, "b")).toBe("You're 2nd by record.");
    expect(
      said([team("a", 9, 1, null), team("me", null, null, null)], "me"),
    ).toBeNull();
    expect(said([team("a", 9, 1, null), team("me", 1, 9, null)], "me")).toBe(
      "You're 2nd by record.",
    );
    expect(said([team("a", null, null, 5), team("b", 1, 1, 1)])).toBe(
      "Team a scored the most.",
    );
  });
});
