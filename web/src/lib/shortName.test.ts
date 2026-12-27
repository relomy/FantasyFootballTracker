import { describe, expect, it } from "vitest";
import { shortName } from "./shortName";

describe("shortName", () => {
  it.each([
    ["Amon St. Vale", "St. Vale"],
    ["Kim Pat Jr.", "Pat"],
    ["Lee Oak Sr", "Oak"],
    ["Ray Marsh II", "Marsh"],
    ["Ray Marsh III", "Marsh"],
    ["Ray Marsh IV", "Marsh"],
    ["Ray Marsh V", "Marsh"],
    ["Cher", "Cher"],
  ])("shortens %s to %s", (full, short) => {
    expect(shortName(full, "WR")).toBe(short);
  });

  it.each(["DEF", "DST"])("gives a %s its nickname", (position) => {
    expect(shortName("Kansas City Chiefs", position)).toBe("Chiefs");
  });
});
