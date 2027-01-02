import { describe, expect, it } from "vitest";
import type {
  ActivityEntry,
  PlayerOwnership,
  Matchup,
  Player,
  ProblemDetails,
  Roster,
  TrendingPlayers,
} from "@/types/dtos";
import { configuredLeagues } from "./fixtures/leagues.ts";
import { WAIVERS_CLEAR_AT } from "./fixtures/ownership.ts";
import { mockResponse, type MockResponse } from "./routes.ts";

const get = (url: string): MockResponse => mockResponse("GET", url);

/** The body as the wire type the web reads; the router is what is under test. */
const bodyOf = <T>(res: MockResponse): T => res.body as T;

const ownershipOf = (id: string) =>
  bodyOf<PlayerOwnership>(get(`/api/players/${id}/ownership`));

const namesFor = (q: string) =>
  bodyOf<Player[]>(get(`/api/players/suggest?q=${q}&limit=10`)).map(
    (p) => p.fullName,
  );

const rosterOf = (id: string) =>
  bodyOf<Roster>(get(`/api/leagues/sleeper/${id}/roster`));

describe("mock API routes", () => {
  it("lists the configured leagues and each league's detail", () => {
    expect(get("/api/leagues")).toEqual({
      status: 200,
      body: configuredLeagues,
    });
    expect(get("/api/leagues/sleeper/mock-sl-2").body).toMatchObject({
      name: "Harbor League",
      platform: "sleeper",
    });
  });

  it("answers 404 with a problem naming a league that is not configured", () => {
    const res = get("/api/leagues/sleeper/nope/roster");
    expect(res.status).toBe(404);
    expect(bodyOf<ProblemDetails>(res).detail).toContain("nope");
  });

  it("marks one team owned-by-me where the fixtures say so, and none in Harbor League", () => {
    expect(rosterOf("mock-sl-1")).toMatchObject({
      teams: [
        { team: { teamId: "t1", ownedByMe: true } },
        { team: { ownedByMe: false } },
        { team: { ownedByMe: false } },
      ],
    });
    expect(rosterOf("mock-sl-2")).toMatchObject({
      teams: [
        { team: { ownedByMe: false } },
        { team: { ownedByMe: false } },
        { team: { ownedByMe: false } },
      ],
    });
  });

  it("flags my roster's players whose team is on a bye this week, and only them", () => {
    const mine = rosterOf("mock-sl-1").teams[0]?.players ?? [];
    const onBye = mine.filter(
      (p) => p.byeThisWeek?.state === "known" && p.byeThisWeek.value,
    );
    expect(onBye.map((p) => p.fullName)).toEqual(["Jonah Pike", "Darius Cole"]);
    expect(
      mine
        .filter((p) => p.byeThisWeek?.state === "unknown")
        .map((p) => p.fullName),
    ).toEqual(["Grant Holloway"]);
    expect(get("/api/players/m-203").body).toMatchObject({
      byeWeek: { state: "known", value: 9 },
    });
    expect(get("/api/players/m-401").body).toMatchObject({
      byeWeek: { state: "unknown", reason: "teamUnmatched" },
    });
  });

  it("sends roster injury status checked: known codes, known none, and one unknown", () => {
    const mine = rosterOf("mock-sl-1").teams[0]?.players ?? [];
    const injuryOf = (name: string) =>
      mine.find((p) => p.fullName === name)?.injuryStatus;
    expect(injuryOf("Theo Vance")).toEqual({ state: "known", value: "Q" });
    expect(injuryOf("Avery Stone")).toEqual({ state: "known", value: null });
    expect(injuryOf("Felix Romero")).toEqual({
      state: "unknown",
      reason: "readFailed",
    });
  });

  it("derives a player's league states from the rosters", () => {
    const states = ownershipOf("m-301").ownerships.map((o) => [
      o.leagueId,
      o.leagueAvailability,
    ]);
    expect(states).toEqual([
      ["mock-sl-1", { state: "onWaivers", waiverClearsAt: WAIVERS_CLEAR_AT }],
      ["mock-sl-2", { state: "owned" }],
      ["mock-espn-1", { state: "freeAgent" }],
    ]);
  });

  it("covers every league availability state somewhere in the fixtures", () => {
    const seen = new Set(
      ["m-202", "m-203", "m-204", "m-301", "m-306"].flatMap((id) =>
        ownershipOf(id).ownerships.map((o) => o.leagueAvailability.state),
      ),
    );
    expect([...seen].toSorted()).toEqual([
      "freeAgent",
      "noRosterSlot",
      "onWaivers",
      "owned",
      "unknown",
    ]);
  });

  it("sends each trending item one entry per configured league", () => {
    const trending = bodyOf<TrendingPlayers>(
      get("/api/trending/players?lookbackHours=168&limit=25"),
    );
    expect(trending.query.lookbackHours).toBe(168);
    const ownership = (id: string) =>
      trending.adds.items.find((i) => i.player.playerId === id)?.ownership;
    const owned = { leagueAvailability: { state: "owned" } };
    expect(ownership("m-202")).toMatchObject([
      owned,
      { leagueAvailability: { state: "unknown" } },
      { leagueAvailability: { state: "noRosterSlot" } },
    ]);
    const someId: unknown = expect.any(String);
    const everywhere = { ...owned, teamId: someId };
    expect(ownership("m-204")).toMatchObject([
      everywhere,
      everywhere,
      everywhere,
    ]);
    expect(ownership("m-307")).toBeNull();
  });

  it("honours the trending limit", () => {
    const trending = bodyOf<TrendingPlayers>(
      get("/api/trending/players?limit=2"),
    );
    expect(trending.adds.items).toHaveLength(2);
    expect(trending.drops.items).toHaveLength(2);
  });

  it("serves recent activity newest first, covering every type, pending and a trade with picks", () => {
    const feed = bodyOf<ActivityEntry[]>(
      get("/api/leagues/sleeper/mock-sl-1/activity?weeks=2"),
    );
    expect(new Set(feed.map((e) => e.type))).toEqual(
      new Set(["waiverClaim", "freeAgentAdd", "drop", "trade", "commissioner"]),
    );
    expect(feed.some((e) => e.status === "pending")).toBe(true);
    expect(feed.find((e) => e.type === "trade")?.picks?.length).toBeGreaterThan(
      0,
    );
    const times = feed.map((e) => Date.parse(e.at));
    expect(times).toEqual(times.toSorted((a, b) => b - a));
  });

  it("serves an empty activity feed for Harbor League and a 404 for an unknown league", () => {
    expect(get("/api/leagues/sleeper/mock-sl-2/activity").body).toEqual([]);
    expect(get("/api/leagues/sleeper/nope/activity").status).toBe(404);
  });

  it("suggests by name, case-insensitively, and nothing for a short query", () => {
    expect(namesFor("BROOKS")).toEqual(["Jalen Brooks"]);
    expect(namesFor("b")).toEqual([]);
  });

  it("sends injury codes the web understands", () => {
    expect(get("/api/players/m-303").body).toMatchObject({
      fullName: "Owen Fischer",
      injuryStatus: "IR",
    });
  });

  it("answers 404 for an unknown player, not an empty success", () => {
    expect(get("/api/players/nope").status).toBe(404);
    expect(get("/api/players/nope/ownership").status).toBe(404);
  });

  it("answers 404 naming a path with no fixture, and 405 for a write", () => {
    const missing = get("/api/standings");
    expect(missing.status).toBe(404);
    expect(bodyOf<ProblemDetails>(missing).detail).toContain("/api/standings");
    expect(mockResponse("POST", "/api/leagues").status).toBe(405);
  });

  it("pairs a league's first two teams, leaves the third unpaired, and 404s an unknown league", () => {
    const of = (team: string) =>
      bodyOf<Matchup>(
        get(`/api/leagues/sleeper/mock-sl-1/matchup?teamId=${team}`),
      );

    expect(of("t1").opponent?.teamId).toBe("t2");
    expect(of("t2").opponent?.teamId).toBe("t1");
    expect(of("t3")).toMatchObject({ opponent: null, starters: [] });
    expect(of("t1").starters.length).toBeGreaterThan(0);
    expect(get("/api/leagues/sleeper/nope/matchup?teamId=t1").status).toBe(404);
  });
});
