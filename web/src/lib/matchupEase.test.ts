import { describe, expect, it } from "vitest";
import { matchupEase } from "./matchupEase";

describe("matchupEase", () => {
  it("calls 25th to 32nd easy and 1st to 8th tough", () => {
    expect([1, 8, 9, 24, 25, 32].map(matchupEase)).toEqual([
      "Tough",
      "Tough",
      null,
      null,
      "Easy",
      "Easy",
    ]);
  });
});
