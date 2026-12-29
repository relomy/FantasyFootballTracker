import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import {
  makeData,
  makeOwnership,
  makePlayer,
  makeSection,
  makeTrendingPlayer,
  ownedIn,
  freeIn,
  onWaiversIn,
} from "@/test/marketFixtures";
import { closestOrThrow } from "@/test/dom";
import type { Roster } from "@/types/dtos";

// Mock the query seam to drive visible states directly; assert user-visible behaviour.
const useTrendingPlayers = vi.fn<(...args: unknown[]) => unknown>();
const useLeaguesQuery = vi.fn<(...args: unknown[]) => unknown>();
const rostersQuery = vi.fn<(...args: unknown[]) => unknown>();
vi.mock("@/queries/nextMatchup", () => ({ useNextMatchup: () => null }));
vi.mock("@/queries/trending", () => ({
  useTrendingPlayers: (...a: unknown[]) => useTrendingPlayers(...a),
}));
vi.mock("@/queries/leagues", () => ({
  useLeaguesQuery: (...a: unknown[]) => useLeaguesQuery(...a),
}));
// The page opens on Waiver ranks; these tests are about the trending tabs.
vi.mock("@/queries/waiverRanks", () => ({
  useWaiverRanks: () => ({ isPending: true, isError: false }),
}));
vi.mock("@/queries/roster", () => ({
  useRostersQuery: (...a: unknown[]) => rostersQuery(...a),
  useRostersFor: (leagues: { provider: string; leagueId: string }[]) =>
    leagues.map((l) => rostersQuery(l.provider, l.leagueId)),
}));

const LEAGUES = [
  { provider: "sleeper", leagueId: "L1", name: "Alpha League", season: 2026 },
  { provider: "sleeper", leagueId: "L2", name: "Beta Bros", season: 2026 },
];

function mockTrending(
  result: Partial<{ data: unknown; isPending: boolean; isError: boolean }>,
) {
  useTrendingPlayers.mockReturnValue({
    data: undefined,
    isPending: false,
    isError: false,
    ...result,
  });
}

const renderPage = () => {
  render(
    <MemoryRouter>
      <TrendingPlayersPage />
    </MemoryRouter>,
  );
  fireEvent.click(screen.getByRole("button", { name: "Rising" }));
};

const noDrops = () => makeSection("drop", []);

beforeEach(() => {
  localStorage.clear();
  useTrendingPlayers.mockReset();
  useLeaguesQuery.mockReturnValue({ data: LEAGUES });
  rostersQuery.mockReturnValue({ data: undefined });
});

afterEach(() => vi.clearAllMocks());

describe("TrendingPlayersPage states", () => {
  it("shows a loading state while trending activity is pending", () => {
    mockTrending({ isPending: true });
    renderPage();
    expect(screen.getByText(/loading the market/i)).toBeInTheDocument();
  });

  it("shows an error state when the query fails", () => {
    mockTrending({ isError: true });
    renderPage();
    expect(screen.getByRole("alert")).toHaveTextContent(
      /couldn.t load the market/i,
    );
  });

  it("surfaces stale, unavailable and partial signal notices", () => {
    const adds = makeSection("add", [makeTrendingPlayer()], {
      isStale: true,
      message: "Showing stale data.",
      isPartial: true,
      omittedCount: 3,
    });
    mockTrending({ data: makeData(adds, noDrops()) });
    renderPage();
    expect(screen.getByText(/showing stale data/i)).toBeInTheDocument();
    expect(
      screen.getByText("Left out 3 players we couldn't identify."),
    ).toBeInTheDocument();
  });

  it("surfaces an unavailable message on the Falling tab", async () => {
    const drops = makeSection("drop", [], {
      isUnavailable: true,
      message: "Drops signal unavailable.",
    });
    mockTrending({ data: makeData(makeSection("add", []), drops) });
    renderPage();
    await userEvent.click(screen.getByRole("button", { name: /falling/i }));
    expect(screen.getByText(/drops signal unavailable/i)).toBeInTheDocument();
  });

  it("re-queries when the lookback window changes", async () => {
    mockTrending({ data: makeData(makeSection("add", []), noDrops()) });
    renderPage();
    expect(useTrendingPlayers).toHaveBeenCalledWith(24);
    await userEvent.click(screen.getByRole("button", { name: "7d" }));
    expect(useTrendingPlayers).toHaveBeenLastCalledWith(168);
  });
});

const risingAdds = () =>
  makeSection("add", [
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a1", fullName: "Free Guy" }),
      activityCount: 4200,
      ownership: makeOwnership({
        availableIn: [freeIn("L1", "Alpha League")],
        ownedIn: [ownedIn("L2", "Beta Bros", "t9")],
      }),
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a2", fullName: "Taken Guy" }),
      activityCount: 8400,
      ownership: makeOwnership({
        ownedIn: [
          ownedIn("L1", "Alpha League", "t9"),
          ownedIn("L2", "Beta Bros", "t9"),
        ],
      }),
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a3", fullName: "Mystery Guy" }),
      ownership: null,
    }),
    makeTrendingPlayer({
      player: makePlayer({ playerId: "a4", fullName: "Slotless Guy" }),
      ownership: makeOwnership({ checkedLeagues: 0 }),
    }),
  ]);

const section = (name: RegExp) => screen.getByRole("region", { name });
const rowOf = (name: string) => closestOrThrow(screen.getByText(name), "li");
const rowButton = (name: RegExp) => screen.getByRole("button", { name });

const showRising = (adds = risingAdds()) => {
  mockTrending({ data: makeData(adds, noDrops()) });
  renderPage();
};

describe("TrendingPlayersPage rising", () => {
  it("shows players you could add as rows with a count and a chip per open league", () => {
    showRising();
    const could = section(/you could add/i);
    expect(within(could).getByText("Free Guy")).toBeInTheDocument();
    expect(within(could).getByText("+4k")).toBeInTheDocument();
    expect(
      within(could).getByText(", open in Alpha League"),
    ).toBeInTheDocument();
    expect(within(could).queryByText("BB")).not.toBeInTheDocument();
    expect(within(could).queryByText("Taken Guy")).not.toBeInTheDocument();
  });

  it("scales the bar to the largest count in either list", () => {
    showRising();
    expect(within(rowOf("Free Guy")).getByTestId("heat")).toHaveStyle({
      width: "50%",
    });
  });

  it("puts the waiver day on a waiver league's chip", () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
    try {
      showRising(
        makeSection("add", [
          makeTrendingPlayer({
            ownership: makeOwnership({
              availableIn: [
                onWaiversIn("L1", "Alpha League", "2026-12-07T12:00:00Z"),
              ],
              ownedIn: [ownedIn("L2", "Beta Bros", "t9")],
            }),
          }),
        ]),
      );
      expect(screen.getByText("AL Mon")).toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it("lists the rest compactly, saying why where it can", () => {
    showRising();
    const rest = section(/everyone else rising/i);
    expect(
      within(rest).getByRole("link", { name: /taken guy/i }),
    ).toHaveAttribute("href", "/player?playerId=a2");
    expect(rowOf("Mystery Guy")).toHaveTextContent("Couldn't check");
    expect(rowOf("Slotless Guy")).toHaveTextContent("No slot in your leagues");
    expect(rowOf("Taken Guy")).not.toHaveTextContent(/check|slot/i);
  });

  it("shows the first eight of the rest until asked for all", async () => {
    showRising(
      makeSection(
        "add",
        Array.from({ length: 10 }, (_, i) =>
          makeTrendingPlayer({
            player: makePlayer({ playerId: `r${i}`, fullName: `Rest ${i}` }),
            ownership: null,
          }),
        ),
      ),
    );
    expect(screen.queryByText("Rest 8")).not.toBeInTheDocument();
    await userEvent.click(rowButton(/show all 10/i));
    expect(screen.getByText("Rest 9")).toBeInTheDocument();
    await userEvent.click(rowButton(/show fewer/i));
    expect(screen.queryByText("Rest 8")).not.toBeInTheDocument();
  });

  it("names the chosen league and keeps it and the lookback across tabs", async () => {
    showRising();
    await userEvent.click(rowButton(/beta bros/i));
    await userEvent.click(rowButton(/^7d$/));
    expect(section(/everyone else rising/i)).toHaveTextContent("Free Guy");
    expect(
      screen.getByText(/couldn't check every league/i),
    ).toBeInTheDocument();
    await userEvent.click(rowButton(/falling/i));
    await userEvent.click(rowButton(/rising/i));
    expect(rowButton(/beta bros/i)).toHaveAttribute("aria-pressed", "true");
    expect(useTrendingPlayers).toHaveBeenLastCalledWith(168);
  });

  it("says none are open when every league was checked", () => {
    showRising(makeSection("add", []));
    expect(
      screen.getByText(/top 25 are open in any of your leagues/i),
    ).toBeInTheDocument();
  });

  it("opens one player's details under the row and closes them with Escape", async () => {
    showRising();
    const row = rowButton(/free guy/i);
    await userEvent.click(row);
    expect(row).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByRole("group", { name: "Free Guy" })).toHaveTextContent(
      "Free agent",
    );
    await userEvent.keyboard("{Escape}");
    expect(
      screen.queryByRole("group", { name: "Free Guy" }),
    ).not.toBeInTheDocument();
    expect(row).toHaveFocus();
  });

  it("marks a player's injury", () => {
    showRising(
      makeSection("add", [
        makeTrendingPlayer({
          player: makePlayer({ injuryStatus: "D" }),
          ownership: makeOwnership({ availableIn: [freeIn("L1", "A")] }),
        }),
      ]),
    );
    expect(screen.getByText("Doubtful")).toBeInTheDocument();
  });

  it("says when the leagues could not be read", () => {
    useLeaguesQuery.mockReturnValue({ data: undefined, isError: true });
    showRising();
    expect(screen.getByRole("alert")).toHaveTextContent(/your leagues/i);
  });

  it("says nothing about the list when the signal is unavailable", () => {
    showRising(makeSection("add", [], { isUnavailable: true }));
    expect(screen.getByText(/signal unavailable/i)).toBeInTheDocument();
    expect(screen.queryByText(/top 25/i)).not.toBeInTheDocument();
  });
});

const drop = (
  id: string,
  fullName: string,
  ownership: Parameters<typeof makeOwnership>[0],
) =>
  makeTrendingPlayer({
    player: makePlayer({ playerId: id, fullName }),
    activityCount: 1500,
    ownership: makeOwnership(ownership),
  });

const team = (teamId: string, ownedByMe: boolean) => ({
  team: { teamId, name: `Team ${teamId}`, owner: "Owner", ownedByMe },
  players: [],
});
// "t2" is mine in every league, unless `mine` is false.
const rosters = (mine = true): { data: Roster } => ({
  data: { leagueId: "L1", teams: [team("t1", false), team("t2", mine)] },
});

async function showFalling(
  drops = makeSection("drop", [
    drop("d1", "Mine Guy", {
      ownedIn: [ownedIn("L1", "Alpha League", "t2")],
      availableIn: [freeIn("L2", "Beta Bros")],
    }),
    drop("d2", "Other Guy", {
      ownedIn: [ownedIn("L1", "Alpha League", "t1")],
      availableIn: [freeIn("L2", "Beta Bros")],
    }),
  ]),
) {
  mockTrending({ data: makeData(makeSection("add", []), drops) });
  renderPage();
  await userEvent.click(screen.getByRole("button", { name: /falling/i }));
}

describe("TrendingPlayersPage falling", () => {
  it("puts your players first with a chip per league that has them", async () => {
    rostersQuery.mockReturnValue(rosters());
    await showFalling();
    const mine = section(/on your teams/i);
    expect(within(mine).getByText("Mine Guy")).toBeInTheDocument();
    expect(within(mine).getByText("−2k")).toBeInTheDocument();
    expect(
      within(mine).getByText(", yours in Alpha League"),
    ).toBeInTheDocument();
    expect(within(mine).queryByText("Other Guy")).not.toBeInTheDocument();
    const rest = section(/everyone else falling/i);
    expect(within(rest).getByText("Open in BB")).toBeInTheDocument();
  });

  it("asks for a team in every league without one, never assuming the first", async () => {
    rostersQuery.mockReturnValue(rosters(false));
    await showFalling();
    const ask = screen.getByText(/pick your team in/i);
    expect(ask).toHaveTextContent(
      "Pick your team in Alpha League and Beta Bros to see which of these are yours",
    );
    expect(
      within(ask).getByRole("link", { name: "Beta Bros" }),
    ).toHaveAttribute("href", "/league/sleeper/L2");
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
  });

  it("says none of your players are falling", async () => {
    rostersQuery.mockReturnValue(rosters());
    await showFalling(
      makeSection("drop", [drop("d2", "Other Guy", { unavailableLeagues: 0 })]),
    );
    expect(
      screen.getByText(/none of your players are in sleeper's 25/i),
    ).toBeInTheDocument();
  });

  it("does not claim none are yours when a league couldn't be checked", async () => {
    rostersQuery.mockReturnValue(rosters());
    await showFalling(
      makeSection("drop", [drop("d2", "Other Guy", { unavailableLeagues: 2 })]),
    );
    expect(screen.getByText(/some of these may be yours/i)).toBeInTheDocument();
    expect(rowOf("Other Guy")).toHaveTextContent("Couldn't check");
  });

  it("waits for the rosters before splitting the list", async () => {
    rostersQuery.mockReturnValue({ data: undefined, isPending: true });
    await showFalling();
    expect(screen.getByText(/checking your teams/i)).toBeInTheDocument();
  });

  it("surfaces an unavailable message", async () => {
    await showFalling(
      makeSection("drop", [], {
        isUnavailable: true,
        message: "Drops signal unavailable.",
      }),
    );
    expect(screen.getByText(/drops signal unavailable/i)).toBeInTheDocument();
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
  });
});
