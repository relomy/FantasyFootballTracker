import { describe, expect, it } from "vitest";
import type { RosterPlayer, RosterSlot } from "@/types/dtos";
import { injuryNews, type Seen, type TeamRead } from "./injuryNews";

const player = (
  playerId: string,
  injuryStatus: RosterPlayer["injuryStatus"] = null,
  slot: RosterSlot = "starter",
): RosterPlayer => ({
  playerId,
  fullName: playerId,
  position: "RB",
  nflTeam: "SF",
  injuryStatus,
  slot,
});

const UNREAD = { state: "unknown", reason: "readFailed" } as const;

const team = (key: string, ...players: RosterPlayer[]): TeamRead => ({
  key,
  team: { teamId: "t1", players },
});

/** What Home would have stored after showing these. */
const after = (reads: TeamRead[], before: Seen | null = null) =>
  injuryNews(before, reads).next;

const rows = (before: Seen | null, reads: TeamRead[]) =>
  injuryNews(before, reads).rows.map((r) => [
    r.player.playerId,
    r.injury.code,
    r.leagues,
  ]);

describe("injuryNews", () => {
  it("counts injured starters when there is nothing to compare with", () => {
    const news = injuryNews(null, [
      team("A", player("p1", "O"), player("p2"), player("p3", "Q", "bench")),
      team("B", player("p1", "O")),
    ]);
    expect(news.uncompared).toEqual({ count: 1, leagues: ["A", "B"] });
    expect(news.compared).toBe(false);
    expect(news.rows).toEqual([]);
    expect(news.clear).toEqual(["A", "B"]);
  });

  it("reports a status that wasn't there, or got worse, worst first", () => {
    const before = after([
      team("A", player("p1"), player("p2", "Q"), player("p3", "O")),
    ]);
    const now = [
      team("A", player("p1", "Q"), player("p2", "O"), player("p3", "Q")),
    ];
    expect(rows(before, now)).toEqual([
      ["p2", "O", ["A"]],
      ["p1", "Q", ["A"]],
    ]);
    expect(injuryNews(before, now).compared).toBe(true);
    expect(injuryNews(before, now).uncompared.count).toBe(0);
    expect(rows(after(now, before), now)).toEqual([]);
  });

  it("is not told of an old injury when a bench player is promoted", () => {
    const before = after([team("A", player("p1", "O", "bench"))]);
    expect(rows(before, [team("A", player("p1", "O"))])).toEqual([]);
  });

  it("forgets a recovered player, so a later injury is new again", () => {
    const hurt = [team("A", player("p1", "Q"))];
    const recovered = after([team("A", player("p1"))], after(hurt));
    expect(rows(recovered, hurt)).toEqual([["p1", "Q", ["A"]]]);
  });

  it("gives one row to a player newly hurt in two leagues", () => {
    const healthy = [team("A", player("p1")), team("B", player("p1"))];
    const hurt = [team("A", player("p1", "O")), team("B", player("p1", "O"))];
    expect(rows(after(healthy), hurt)).toEqual([["p1", "O", ["A", "B"]]]);
  });

  it("keeps what was stored for a league it couldn't read", () => {
    const hurt = team("B", player("p2", "O"));
    const before = after([team("A", player("p1")), hurt]);
    const news = injuryNews(before, [
      team("A", player("p1")),
      { key: "B", team: null },
    ]);
    expect(news.clear).toEqual(["A"]);
    expect(news.unchecked).toEqual(["B"]);
    expect(rows(news.next, [hurt])).toEqual([]);
  });

  it("keeps a player's status when it couldn't be read, and is never clear", () => {
    const before = after([team("A", player("p1", "O"), player("p2"))]);
    const news = injuryNews(before, [
      team("A", player("p1", UNREAD), player("p2", "Q")),
    ]);
    expect(news.clear).toEqual([]);
    expect(news.unchecked).toEqual(["A"]);
    expect(news.rows.map((r) => r.player.playerId)).toEqual(["p2"]);
    expect(rows(news.next, [team("A", player("p1", "O"))])).toEqual([]);
  });

  it("doesn't call a status new when it was never read before", () => {
    const before = after([team("A", player("p1", UNREAD))]);
    expect(rows(before, [team("A", player("p1", "O"))])).toEqual([]);
  });

  it("starts over when another team is picked", () => {
    const before = after([team("A", player("p1"))]);
    const other: TeamRead = {
      key: "A",
      team: { teamId: "t2", players: [player("p9", "O")] },
    };
    const news = injuryNews(before, [other]);
    expect(news.rows).toEqual([]);
    expect(news.uncompared).toEqual({ count: 1, leagues: ["A"] });
  });

  it("counts, per league, injured starters it has nothing to compare with", () => {
    const before = after([team("A", player("p1"))]);
    const news = injuryNews(before, [
      team("A", player("p1", "O")),
      team("B", player("p2", "Q"), player("p3")),
    ]);
    expect(news.compared).toBe(true);
    expect(news.rows.map((r) => r.player.playerId)).toEqual(["p1"]);
    expect(news.uncompared).toEqual({ count: 1, leagues: ["B"] });
  });

  it("counts an injured starter whose status was never read before", () => {
    const before = after([team("A", player("p1", UNREAD), player("p2"))]);
    const news = injuryNews(before, [
      team("A", player("p1", "O"), player("p2")),
    ]);
    expect(news.uncompared).toEqual({ count: 1, leagues: ["A"] });
  });

  it("is not clear when a player it can't place got hurt", () => {
    const before = after([team("A", player("p1", null, "unknown"))]);
    const news = injuryNews(before, [team("A", player("p1", "O", "unknown"))]);
    expect(news.rows).toEqual([]);
    expect(news.unchecked).toEqual(["A"]);
    expect(news.clear).toEqual([]);
  });
});
