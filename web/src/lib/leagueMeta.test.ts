import { describe, expect, it } from "vitest";
import { buildLeagueMeta, labelLeagues, leagueKey } from "./leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";

const lg = (leagueId: string, name: string): ConfiguredLeague => ({
  provider: "sleeper",
  leagueId,
  name,
  season: 2026,
});
const key = (id: string) => leagueKey("sleeper", id);

describe("buildLeagueMeta", () => {
  it("abbreviates multi-word names to initials and single words to two letters", () => {
    const meta = buildLeagueMeta([
      lg("1", "Dynasty Warriors Club"),
      lg("2", "Shamrock"),
    ]);
    expect(meta[key("1")]?.code).toBe("DWC");
    expect(meta[key("2")]?.code).toBe("SH");
  });

  it("ignores a leading 'The'", () => {
    expect(buildLeagueMeta([lg("1", "The Big League")])[key("1")]?.code).toBe(
      "BL",
    );
  });

  it("de-duplicates colliding codes", () => {
    const meta = buildLeagueMeta([
      lg("1", "Alpha Beta"),
      lg("2", "Another Bunch"),
    ]);
    expect(meta[key("1")]?.code).toBe("AB");
    expect(meta[key("2")]?.code).not.toBe("AB");
  });

  it("keys by provider so equal ids on different providers do not collide", () => {
    expect(leagueKey("espn", "1")).not.toBe(leagueKey("sleeper", "1"));
  });
});

describe("labelLeagues", () => {
  it("lists each league in configured order with its key and meta", () => {
    const leagues = [lg("1", "Alpha Beta"), lg("2", "Gamma")];
    const labelled = labelLeagues(leagues).map((l) => ({
      league: l.league,
      key: l.key,
      code: l.meta.code,
    }));
    expect(labelled).toEqual([
      { league: leagues[0], key: key("1"), code: "AB" },
      { league: leagues[1], key: key("2"), code: "GA" },
    ]);
  });
});
