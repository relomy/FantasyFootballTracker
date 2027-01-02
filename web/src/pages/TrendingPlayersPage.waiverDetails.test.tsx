// Choosing a Waiver ranks cell: the details, drop hint and league links.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import {
  makeData,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
} from "@/test/marketFixtures";
import {
  LEAGUES,
  entry,
  free,
  noSlot,
  ranking,
  ready,
  renderMarket,
  rosterWith,
  taken,
  unmatched,
  waivers,
} from "@/test/waiverRanksPage";
import type * as apiClient from "@/lib/apiClient";
import type { ExpertPanel, Roster } from "@/types/dtos";

const getWaiverRanks = vi.fn<typeof apiClient.getWaiverRanks>();
const getRosters = vi.fn<typeof apiClient.getRosters>();
const getTrendingPlayers = vi.fn<typeof apiClient.getTrendingPlayers>();
vi.mock("@/lib/apiClient", () => ({
  getNextMatchup: () => Promise.resolve({ nextMatchup: null }),
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getRosters: (...a: Parameters<typeof apiClient.getRosters>) =>
    getRosters(...a),
  getTrendingPlayers: (...a: Parameters<typeof apiClient.getTrendingPlayers>) =>
    getTrendingPlayers(...a),
  getLeagues: () => Promise.resolve(LEAGUES),
}));

const ada = entry("RB1", "Ada Addable", [free, taken, waivers]);
const RANKS = ready([
  ranking("RB", [
    {
      ...ada,
      faabRange: { low: 0, high: 5 },
      expertNote: "Invented note: more carries coming.",
    },
    {
      ...entry("RB2", "Zed Zero", [taken, noSlot, taken]),
      faabRange: { low: 0, high: 0 },
    },
    { ...unmatched("RB3", "Remy Offbook"), expertNote: "Invented stash." },
    entry("RB4", "Mo Mine", [taken, taken, taken]),
  ]),
]);
const PROS = ready(
  [
    ranking("RB", [
      {
        ...entry("RB9", "Ada Addable"),
        playerPageUrl: "https://example.test/ada",
      },
      entry("RB12", "Dud Bench"),
    ]),
  ],
  { panel: "fantasyPros" },
);

const roster = (leagueId: string): Roster => {
  const base = rosterWith(leagueId, leagueId === "L2" ? ["Mo Mine"] : []);
  const [mine] = base.teams;
  if (mine && leagueId === "L1")
    mine.players = [
      {
        ...makePlayer({ playerId: "Dud Bench", fullName: "Dud Bench" }),
        slot: "bench",
      },
    ];
  return base;
};

const dropped = makeData(
  makeSection("add", []),
  makeSection("drop", [
    makeTrendingPlayer({
      player: makePlayer({ playerId: "Dud Bench" }),
      activityCount: 289_000,
    }),
  ]),
);
const quiet = makeData(makeSection("add", []), makeSection("drop", []));

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-05T20:00:00Z") });
  localStorage.clear();
  window.scrollTo = vi.fn();
  window.scrollBy = vi.fn();
  getWaiverRanks
    .mockReset()
    .mockImplementation((panel: ExpertPanel) =>
      Promise.resolve(panel === "fantasyPros" ? PROS : RANKS),
    );
  getRosters
    .mockReset()
    .mockImplementation((_, leagueId) => Promise.resolve(roster(leagueId)));
  getTrendingPlayers
    .mockReset()
    .mockImplementation((hours) =>
      Promise.resolve(hours === 24 ? quiet : dropped),
    );
});

afterEach(() => {
  vi.useRealTimers();
});

const cell = (name: string) =>
  screen.findByRole("button", { name: new RegExp(`^${name}, RB`) });
const choose = async (name: string) => userEvent.click(await cell(name));
const details = (name: string) => screen.getByRole("group", { name });
const rows = (name: string) =>
  [...details(name).querySelectorAll("dt")].map((dt) => [
    dt.textContent,
    dt.nextElementSibling?.textContent,
  ]);

describe("Waiver ranks player details", () => {
  it("mark the other panel's rank and the drop hint when its ranks are stale", async () => {
    const stale = structuredClone(PROS);
    for (const list of stale.positions)
      if (list.state === "ready") list.isStale = true;
    getWaiverRanks.mockImplementation((panel: ExpertPanel) =>
      Promise.resolve(panel === "fantasyPros" ? stale : RANKS),
    );
    renderMarket();
    await choose("Ada Addable");

    await screen.findByText(/could drop/);
    expect(rows("Ada Addable")).toContainEqual([
      "Also",
      "FantasyPros RB9 (may be out of date)",
    ]);
    expect(rows("Ada Addable")).toContainEqual([
      "To fit",
      "AL: could drop Dud Bench (dropped 289k this week). Still ranked (may be out of date).",
    ]);
  });

  it("show each league, FAAB, the other panel, the note and who to drop", async () => {
    renderMarket();
    await choose("Ada Addable");

    await screen.findByText(/could drop/);
    expect(rows("Ada Addable")).toEqual([
      ["AL", "Free agent, add now"],
      ["BB", "Taken"],
      ["CC", "On waivers until Wed"],
      ["FAAB", "Footballers suggest 0–5"],
      ["Also", "FantasyPros RB9"],
      [
        "To fit",
        "AL: could drop Dud Bench (dropped 289k this week). Still ranked.",
      ],
    ]);
    expect(details("Ada Addable")).toHaveTextContent("more carries coming");
    expect(
      within(details("Ada Addable")).getByRole("link", { name: "Ada Addable" }),
    ).toHaveAttribute("href", "/player?playerId=Ada%20Addable");
  });

  it("say the other panel is being checked while it loads", async () => {
    getWaiverRanks.mockImplementation((panel: ExpertPanel) =>
      panel === "fantasyPros" ? new Promise(() => {}) : Promise.resolve(RANKS),
    );
    renderMarket();
    await choose("Ada Addable");
    expect(rows("Ada Addable")).toContainEqual(["Also", "Checking…"]);
  });

  it("link to the leagues where the player can be added, in a new tab", async () => {
    renderMarket();
    await choose("Ada Addable");

    const links = within(details("Ada Addable"))
      .getAllByRole("link", { name: /on Sleeper/ })
      .map((a) => [
        a.textContent,
        a.getAttribute("href"),
        a.getAttribute("target"),
      ]);
    expect(links).toEqual([
      ["AL on Sleeper", "https://sleeper.com/leagues/L1/players", "_blank"],
      ["CC on Sleeper", "https://sleeper.com/leagues/L3/players", "_blank"],
    ]);
  });

  it("read 0–0 as bid nothing, and leave out rows with nothing to say", async () => {
    renderMarket();
    await choose("Zed Zero");

    expect(rows("Zed Zero")).toEqual([
      ["AL", "Taken"],
      ["BB", "No slot"],
      ["CC", "Taken"],
      ["FAAB", "Footballers suggest bidding nothing"],
    ]);
    expect(
      within(details("Zed Zero")).queryByRole("link", { name: /on Sleeper/ }),
    ).not.toBeInTheDocument();
  });

  it("open for an unmatched player with no links", async () => {
    renderMarket();
    await choose("Remy Offbook");

    expect(details("Remy Offbook")).toHaveTextContent(
      "We couldn't match this player to your leagues",
    );
    expect(details("Remy Offbook")).toHaveTextContent("Invented stash.");
    expect(
      within(details("Remy Offbook")).queryByRole("link"),
    ).not.toBeInTheDocument();
  });

  it("close on a second choice or Escape, keeping focus on the cell", async () => {
    renderMarket();
    await choose("Ada Addable");
    const chosen = await cell("Ada Addable");
    expect(chosen).toHaveFocus();
    expect(chosen).toHaveAttribute("aria-expanded", "true");

    await userEvent.click(chosen);
    expect(screen.queryByRole("group", { name: "Ada Addable" })).toBeNull();
    expect(chosen).toHaveFocus();

    await userEvent.click(chosen);
    await userEvent.tab();
    await userEvent.keyboard("{Escape}");
    expect(screen.queryByRole("group", { name: "Ada Addable" })).toBeNull();
    expect(chosen).toHaveFocus();
  });

  it("follow the chosen cell, and only one is open", async () => {
    renderMarket();
    await choose("Ada Addable");
    await choose("Zed Zero");

    expect(screen.queryByRole("group", { name: "Ada Addable" })).toBeNull();
    const items = within(
      screen.getByRole("region", { name: "RB" }),
    ).getAllByRole("listitem");
    const at = items.findIndex((li) => li.contains(details("Zed Zero")));
    expect(items[at - 1]).toContainElement(await cell("Zed Zero"));
  });

  it("sit in the side panel on a wide screen", async () => {
    vi.stubGlobal(
      "matchMedia",
      vi.fn().mockReturnValue({
        matches: true,
        addEventListener: vi.fn(),
        removeEventListener: vi.fn(),
      }),
    );
    renderMarket();
    const panel = await screen.findByRole("complementary", {
      name: "Player details",
    });
    expect(panel).toHaveTextContent("Choose a player to see details here.");

    await choose("Ada Addable");
    expect(panel).toContainElement(details("Ada Addable"));
    vi.unstubAllGlobals();
  });
});

describe("Waiver ranks details when a read fails", () => {
  it("says the other panel and the drop hint couldn't be checked", async () => {
    getWaiverRanks.mockImplementation((panel: ExpertPanel) =>
      panel === "fantasyPros"
        ? Promise.reject(new Error("down"))
        : Promise.resolve(RANKS),
    );
    getTrendingPlayers.mockRejectedValue(new Error("down"));
    renderMarket();
    await choose("Ada Addable");

    expect(
      await screen.findByText("Couldn't check FantasyPros"),
    ).toBeInTheDocument();
    expect(
      await screen.findByText("AL: couldn't check who to drop"),
    ).toBeInTheDocument();
  });

  it("says it couldn't check whether a taken player is yours", async () => {
    getRosters.mockImplementation((_, leagueId) =>
      leagueId === "L2"
        ? Promise.reject(new Error("down"))
        : Promise.resolve(roster(leagueId)),
    );
    renderMarket();
    await choose("Mo Mine");

    expect(
      await screen.findByText("Taken, couldn't check if yours"),
    ).toBeInTheDocument();
  });

  it("never reads Taken before the roster says it is yours", async () => {
    getRosters.mockImplementation((_, leagueId) =>
      leagueId === "L2"
        ? new Promise(() => {})
        : Promise.resolve(roster(leagueId)),
    );
    renderMarket();

    expect(await cell("Mo Mine")).toHaveAccessibleName(
      "Mo Mine, RB4, checking",
    );
    await choose("Mo Mine");
    expect(rows("Mo Mine")[1]).toEqual(["BB", "Checking…"]);
  });
});
