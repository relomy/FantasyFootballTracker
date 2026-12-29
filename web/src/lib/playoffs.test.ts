import { describe, expect, it } from "vitest";
import {
  championDecided,
  finalSet,
  semifinalsLive,
} from "@/mock/fixtures/playoffs";
import type { PlayoffBracket } from "@/types/dtos";
import { undecidedText, yourGameName } from "./playoffs";

function bracketOf({ bracket }: { bracket: PlayoffBracket | null }) {
  if (!bracket) throw new Error("fixture");
  return structuredClone(bracket);
}

describe("undecidedText", () => {
  const bracket = bracketOf(semifinalsLive);
  const winner = {
    kind: "awaited",
    outcome: "winner",
    gameId: "r2g2",
  } as const;

  it("names the seeds of the game it waits on, best first", () => {
    expect(undecidedText(winner, bracket, "bracket")).toBe(
      "Winner of 2\u00a0vs\u00a06",
    );
    expect(
      undecidedText({ ...winner, outcome: "loser" }, bracket, "card"),
    ).toBe("Loser of 2\u00a0seed\u00a0vs\u00a06\u00a0seed");
  });

  it.each([
    ["a spot with no feeding game", { kind: "open" } as const],
    ["a game it can't find", { ...winner, gameId: "r9g9" }],
    ["a game still short of a team", { ...winner, gameId: "r3g1" }],
  ])("reads To be decided for %s", (_, spot) => {
    expect(undecidedText(spot, bracket, "bracket")).toBe("To be decided");
  });
});

describe("yourGameName", () => {
  it("calls an earlier round's game a playoff game", () => {
    const bracket = bracketOf(semifinalsLive);
    const [first] = bracket.rounds;
    for (const g of first?.games ?? []) g.thisWeek = true;
    for (const g of bracket.rounds[1]?.games ?? []) g.thisWeek = false;

    expect(yourGameName(bracket, "e1")).toBe("playoff game");
  });

  it("names a placement game, with its place when known", () => {
    expect(yourGameName(bracketOf(semifinalsLive), "e2")).toBe(
      "placement game",
    );
    expect(yourGameName(bracketOf(finalSet), "e3")).toBe("3rd place game");
  });

  it("is null with no game this week", () => {
    expect(yourGameName(bracketOf(championDecided), "e1")).toBeNull();
  });
});
