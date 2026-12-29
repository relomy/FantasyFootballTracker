import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import HomePage from "./HomePage";
import {
  freeIn,
  makeData,
  makeOwnership,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
  onWaiversIn,
  ownedIn,
} from "@/test/marketFixtures";
import type {
  ExpertPanel,
  LeagueAvailability,
  TrendingSection,
  WaiverRankEntry,
  WaiverRanking,
  WaiverRanks,
} from "@/types/dtos";

type Read = { data?: unknown; isPending: boolean; isError: boolean };

const useTrendingPlayers = vi.fn<(...args: unknown[]) => Read>();
const useLeaguesQuery = vi.fn<() => Read>();
const useWaiverRanks = vi.fn<(panel: ExpertPanel) => Read>();
const rosterRead = vi.fn<(leagueId: string) => Partial<Read>>();
vi.mock("@/queries/nextMatchup", () => ({ useNextMatchup: () => null }));
vi.mock("@/queries/trending", () => ({
  useTrendingPlayers: (...a: unknown[]) => useTrendingPlayers(...a),
}));
vi.mock("@/queries/leagues", () => ({
  useLeaguesQuery: () => useLeaguesQuery(),
}));
vi.mock("@/queries/waiverRanks", () => ({
  useWaiverRanks: (panel: ExpertPanel) => useWaiverRanks(panel),
}));
vi.mock("@/queries/roster", () => ({
  useRostersFor: (leagues: { leagueId: string }[]) =>
    leagues.map((l) => rosterRead(l.leagueId)),
}));

const LEAGUES = [
  { provider: "sleeper", leagueId: "L1", name: "Alpha League", season: 2026 },
  { provider: "sleeper", leagueId: "L2", name: "Beta Bros", season: 2026 },
];

const read = (data: unknown): Read => ({
  data,
  isPending: false,
  isError: false,
});
const pending: Read = { isPending: true, isError: false };
const failed: Read = { isPending: false, isError: true };

const openOwnership = makeOwnership({
  availableIn: [freeIn("L1", "Alpha League")],
  ownedIn: [ownedIn("L2", "Beta Bros", "t9")],
});
const takenOwnership = makeOwnership({
  ownedIn: [
    ownedIn("L1", "Alpha League", "t9"),
    ownedIn("L2", "Beta Bros", "t9"),
  ],
});

const add = (fullName: string, count: number, ownership = openOwnership) =>
  makeTrendingPlayer({
    player: makePlayer({ playerId: fullName, fullName }),
    activityCount: count,
    ownership,
  });

const adds = (
  items: ReturnType<typeof add>[],
  o: Partial<TrendingSection> = {},
) => read(makeData(makeSection("add", items, o), makeSection("drop", [])));

const FREE: LeagueAvailability = { state: "freeAgent" };
const TAKEN: LeagueAvailability = { state: "owned" };

const verdict = (
  leagueId: string,
  leagueName: string,
  leagueAvailability: LeagueAvailability,
) => ({ provider: "sleeper", leagueId, leagueName, leagueAvailability });

const ranked = (
  fullName: string,
  waiverRank: string,
  [alpha, beta]: [LeagueAvailability, LeagueAvailability] = [FREE, TAKEN],
): WaiverRankEntry => ({
  player: makePlayer({
    playerId: fullName,
    fullName,
    position: waiverRank.replace(/\d+$/, ""),
  }),
  waiverRank,
  ownershipHeadline: "ownedInSome",
  leagues: [
    verdict("L1", "Alpha League", alpha),
    verdict("L2", "Beta Bros", beta),
  ],
});

const panelRead = (
  panel: ExpertPanel,
  entries: WaiverRankEntry[],
  extra: WaiverRanking[] = [],
): Read =>
  read({
    panel,
    state: "ready",
    week: 16,
    isStale: false,
    positions: [
      ...["QB", "RB", "WR", "TE"].map((position): WaiverRanking => {
        const of = entries.filter((e) => e.player?.position === position);
        return {
          position,
          state: "ready",
          isStale: false,
          totalRanked: of.length,
          entries: of,
        };
      }),
      ...extra,
    ],
  } satisfies WaiverRanks);

function ranks(
  footballers: WaiverRankEntry[] | Read,
  pros: WaiverRankEntry[] | Read = footballers,
) {
  const of = (panel: ExpertPanel, v: WaiverRankEntry[] | Read) =>
    Array.isArray(v) ? panelRead(panel, v) : v;
  useWaiverRanks.mockImplementation((panel) =>
    panel === "fantasyFootballers" ? of(panel, footballers) : of(panel, pros),
  );
}

const renderHome = () =>
  render(
    <MemoryRouter>
      <HomePage />
    </MemoryRouter>,
  );

const region = (name: RegExp) => screen.getByRole("region", { name });
const worth = () => region(/worth adding/i);
const quiet = () => region(/quiet on sleeper/i);
const names = (scope: HTMLElement) =>
  within(scope)
    .queryAllByRole("button", { expanded: false })
    .map((b) => b.querySelector(".type-name")?.firstChild?.textContent)
    .filter(Boolean);
const choose = (name: string) =>
  userEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  localStorage.clear();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-26T18:00:00Z"));
  useLeaguesQuery.mockReturnValue(read(LEAGUES));
  rosterRead.mockReturnValue({ data: undefined });
  useTrendingPlayers.mockReturnValue(adds([]));
  ranks([]);
});

afterEach(() => {
  vi.useRealTimers();
  vi.resetAllMocks();
});

describe("Home top line", () => {
  it("says the NFL week and the date", () => {
    renderHome();
    expect(screen.getByText("Week 16")).toBeInTheDocument();
    expect(screen.getByText("Saturday, Dec 26")).toBeInTheDocument();
  });

  it("says only the date when no source knows the week", () => {
    ranks(failed);
    renderHome();
    expect(screen.queryByText(/^Week/)).not.toBeInTheDocument();
    expect(screen.getByText("Saturday, Dec 26")).toBeInTheDocument();
  });
});

describe("Home worth adding", () => {
  it("lists open players most added first, whatever order they came in, six at most", () => {
    useTrendingPlayers.mockReturnValue(
      adds([
        add("Cal", 3000),
        add("Ann", 9000),
        add("Taken", 99000, takenOwnership),
        add("Bo", 5000),
        add("Di", 2000),
        add("Ed", 1000),
        add("Fay", 8000),
        add("Gus", 500),
      ]),
    );
    renderHome();
    expect(names(worth())).toEqual(["Ann", "Fay", "Bo", "Cal", "Di", "Ed"]);
    expect(within(worth()).getByText("+9k")).toBeInTheDocument();
    expect(useTrendingPlayers).toHaveBeenCalledWith(24, 100);
    expect(worth()).toHaveTextContent("Top 6 of 7");
  });

  it("claims no cap when it shows everyone", () => {
    useTrendingPlayers.mockReturnValue(adds([add("Ann", 9000)]));
    renderHome();
    expect(worth()).not.toHaveTextContent(/Top \d/);
  });

  it("narrows to the chosen league", async () => {
    useTrendingPlayers.mockReturnValue(
      adds([
        add("Ann", 9000),
        add(
          "Bo",
          5000,
          makeOwnership({
            availableIn: [onWaiversIn("L2", "Beta Bros")],
            ownedIn: [ownedIn("L1", "Alpha League", "t9")],
          }),
        ),
      ]),
    );
    renderHome();
    await choose("Beta Bros");
    expect(names(worth())).toEqual(["Bo"]);
  });

  it("opens a player's details under the row", async () => {
    useTrendingPlayers.mockReturnValue(adds([add("Ann", 9000)]));
    renderHome();
    await userEvent.click(within(worth()).getByRole("button", { name: /Ann/ }));
    expect(
      within(worth()).getByRole("group", { name: "Ann" }),
    ).toHaveTextContent("Free agent, add now");
  });

  it("says when there is nothing to add, and keeps the way to Market", async () => {
    renderHome();
    expect(worth()).toHaveTextContent(
      "Nothing worth adding in your leagues right now.",
    );
    expect(
      screen.getByRole("link", { name: "See everyone in Market" }),
    ).toHaveAttribute("href", "/trending");
    await choose("Alpha League");
    expect(worth()).toHaveTextContent("Nothing worth adding in AL right now.");
  });

  it("does not claim there is nothing when a league couldn't be checked", () => {
    useTrendingPlayers.mockReturnValue(
      adds([
        add(
          "Ann",
          9000,
          makeOwnership({
            ownedIn: [ownedIn("L1", "Alpha League", "t9")],
            unavailableLeagues: 1,
          }),
        ),
      ]),
    );
    renderHome();
    expect(worth()).toHaveTextContent("couldn't check every league");
    expect(worth()).not.toHaveTextContent("Nothing worth adding");
  });

  it("dashes the chip of a league that can't be read", () => {
    rosterRead.mockImplementation((id) =>
      id === "L2" ? { isError: true } : { data: undefined },
    );
    useTrendingPlayers.mockReturnValue(adds([add("Ann", 9000)]));
    renderHome();
    expect(
      screen.getByRole("button", { name: "Beta Bros, couldn't check" }),
    ).toHaveClass("border-dashed");
    expect(names(worth())).toEqual(["Ann"]);
  });

  it.each([
    ["the request fails", failed],
    ["Sleeper is unavailable", adds([], { isUnavailable: true })],
  ])("says so when %s, never that there is nothing", (_, result) => {
    useTrendingPlayers.mockReturnValue(result);
    renderHome();
    expect(worth()).toHaveTextContent("Couldn't check Sleeper's adds");
    expect(worth()).not.toHaveTextContent("Nothing worth adding");
    expect(quiet()).toHaveTextContent("Couldn't check Sleeper's adds.");
  });

  it("shows loading as neither nothing nor failed", () => {
    useTrendingPlayers.mockReturnValue(pending);
    renderHome();
    expect(within(worth()).getByRole("status")).toBeInTheDocument();
    expect(within(quiet()).getByRole("status")).toBeInTheDocument();
    expect(
      screen.queryByText(/nothing worth|couldn't/i),
    ).not.toBeInTheDocument();
  });

  it("says how many adds were left out", () => {
    useTrendingPlayers.mockReturnValue(
      adds([add("Ann", 9000)], { isPartial: true, omittedCount: 1 }),
    );
    renderHome();
    expect(worth()).toHaveTextContent(
      "Left out 1 player we couldn't identify.",
    );
  });
});

describe("Home quiet on Sleeper", () => {
  it("says how many it leaves out past five", () => {
    ranks(
      ["A", "B", "C", "D", "E", "F", "G"].map((n, i) =>
        ranked(`${n} Back`, `RB${i + 1}`),
      ),
    );
    renderHome();
    expect(names(quiet())).toHaveLength(5);
    expect(quiet()).toHaveTextContent("Top 5 of 7");
  });

  it("lists players both panels rank, open and not being added, in the Footballers' order", () => {
    useTrendingPlayers.mockReturnValue(adds([add("Added", 9000)]));
    ranks(
      [
        ranked("Wide Two", "WR2"),
        ranked("Back Two", "RB2"),
        ranked("Tight One", "TE1"),
        ranked("Added", "RB1"),
        ranked("Taken", "QB1", [TAKEN, TAKEN]),
        ranked("Footballers Only", "QB2"),
      ],
      // FantasyPros ranks them the other way round; its ranks never move anyone.
      [
        ranked("Wide Two", "WR1"),
        ranked("Back Two", "RB9"),
        ranked("Tight One", "TE9"),
        ranked("Added", "RB1"),
        ranked("Taken", "QB1", [TAKEN, TAKEN]),
      ],
    );
    renderHome();
    expect(names(quiet())).toEqual(["Tight One", "Back Two", "Wide Two"]);
    expect(quiet()).toHaveTextContent("In the Footballers' order");
    expect(within(quiet()).queryByTestId("heat")).not.toBeInTheDocument();
  });

  it("breaks rank ties by position, then name, and shows five at most", () => {
    ranks(
      ["WR1", "RB1", "QB1", "QB2", "RB2", "WR2"].map((r) =>
        ranked(`P ${r}`, r),
      ),
    );
    renderHome();
    expect(names(quiet())).toEqual([
      "P QB1",
      "P RB1",
      "P WR1",
      "P QB2",
      "P RB2",
    ]);
  });

  it("still asks for both panels with one league chosen", async () => {
    ranks(
      [ranked("Both", "RB1"), ranked("One", "RB2")],
      [ranked("Both", "RB1")],
    );
    renderHome();
    await choose("Alpha League");
    expect(names(quiet())).toEqual(["Both"]);
    await choose("Beta Bros");
    expect(quiet()).toHaveTextContent(
      "No one ranked by both experts is open and quiet in BB.",
    );
  });

  it.each([
    ["Couldn't check FantasyPros.", failed],
    [
      "FantasyPros hasn't published week 16 ranks yet.",
      read({ panel: "fantasyPros", state: "notPublished", week: 16 }),
    ],
    [
      "FantasyPros isn't set up.",
      read({ panel: "fantasyPros", state: "notConfigured" }),
    ],
  ])("says %s instead of the list, and still shows adds", (said, pros) => {
    useTrendingPlayers.mockReturnValue(adds([add("Ann", 9000)]));
    ranks([ranked("Both", "RB1")], pros);
    renderHome();
    expect(quiet()).toHaveTextContent(said);
    expect(names(quiet())).toEqual([]);
    expect(quiet()).not.toHaveTextContent("order");
    expect(names(worth())).toEqual(["Ann"]);
  });

  it("says which position of a panel it couldn't check", () => {
    useWaiverRanks.mockImplementation((panel) =>
      panelRead(
        panel,
        [ranked("Both", "RB1")],
        panel === "fantasyPros"
          ? [{ position: "DST", state: "unavailable" }]
          : [],
      ),
    );
    renderHome();
    expect(names(quiet())).toEqual(["Both"]);
    expect(quiet()).toHaveTextContent("Couldn't check FantasyPros DST ranks.");
  });

  it("does not claim there is nothing when a position didn't load", () => {
    useWaiverRanks.mockImplementation((panel) =>
      panelRead(panel, [], [{ position: "DST", state: "unavailable" }]),
    );
    renderHome();
    expect(quiet()).toHaveTextContent(
      "We found no one, but couldn't check everything.",
    );
  });

  it("does not claim there is nothing when a league couldn't be checked", () => {
    ranks([
      ranked("Both", "RB1", [
        { state: "unknown", reason: "unavailableLeague" },
        TAKEN,
      ]),
    ]);
    renderHome();
    expect(quiet()).toHaveTextContent("couldn't check every league");
  });
});
