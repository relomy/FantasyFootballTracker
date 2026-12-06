import { describe, expect, it } from "vitest";
import {
  buildLeagueMeta,
  hueColor,
  labelLeagues,
  leagueKey,
} from "./leagueMeta";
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
      lg("2", "Shadynasty"),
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

  it("assigns distinct hues in configured order, stable across calls", () => {
    const leagues = [lg("1", "A"), lg("2", "B"), lg("3", "C")];
    const a = buildLeagueMeta(leagues);
    expect(buildLeagueMeta(leagues)).toEqual(a);
    const hues = leagues.map((l) => a[key(l.leagueId)]?.hue);
    expect(new Set(hues).size).toBe(3);
  });

  it("starts the hues over after five leagues", () => {
    const hues = labelLeagues(
      ["1", "2", "3", "4", "5", "6"].map((id) => lg(id, `League ${id}`)),
    ).map(({ meta }) => meta.hue);
    expect(new Set(hues.slice(0, 5)).size).toBe(5);
    expect(hues[5]).toBe(hues[0]);
  });

  it("keys by provider so equal ids on different providers do not collide", () => {
    expect(leagueKey("espn", "1")).not.toBe(leagueKey("sleeper", "1"));
  });
});

describe("labelLeagues", () => {
  it("lists each league in configured order with its key and meta", () => {
    // Hues have their own tests above; this one pins order, keys and codes.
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

describe("hueColor", () => {
  it("is the one hue formula, with an optional alpha", () => {
    expect(hueColor(150)).toBe("hsl(150 65% 48%)");
    expect(hueColor(150, 0.18)).toBe("hsl(150 65% 48% / 0.18)");
  });
});
