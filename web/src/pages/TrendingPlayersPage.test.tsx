import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import TrendingPlayersPage from "./TrendingPlayersPage";
import type {
  OwnershipSummary,
  PlayerDetail,
  TrendingPlayer,
  TrendingPlayers,
  TrendingSection,
} from "@/types/dtos";

// Mock the query seam so we can drive the page's visible states directly. This is
// the highest existing seam: render the page with controlled query results and a
// router, then assert user-visible behavior rather than implementation details.
const useTrendingPlayers = vi.fn();
vi.mock("@/queries/trending", () => ({
  useTrendingPlayers: (...args: unknown[]) => useTrendingPlayers(...args),
}));

function makePlayer(overrides: Partial<PlayerDetail> = {}): PlayerDetail {
  return {
    playerId: "p1",
    fullName: "Player One",
    position: "RB",
    nflTeam: "SF",
    ...overrides,
  };
}

function makeOwnership(
  overrides: Partial<OwnershipSummary> = {},
): OwnershipSummary {
  return {
    availability: "available",
    ownedLeagues: 0,
    checkedLeagues: 3,
    unavailableLeagues: 0,
    ownedIn: [],
    availableIn: [],
    asOfUtc: null,
    ...overrides,
  };
}

function makeTrendingPlayer(
  overrides: Partial<TrendingPlayer> = {},
): TrendingPlayer {
  return {
    player: makePlayer(),
    activityCount: 100,
    ownership: makeOwnership(),
    ...overrides,
  };
}

function makeSection(
  activityType: "add" | "drop",
  items: TrendingPlayer[],
  overrides: Partial<TrendingSection> = {},
): TrendingSection {
  return {
    activityType,
    lookbackHours: 24,
    limit: 25,
    items,
    fetchedAtUtc: new Date().toISOString(),
    isStale: false,
    isUnavailable: false,
    isPartial: false,
    omittedCount: 0,
    message: null,
    ...overrides,
  };
}

function makeData(
  adds: TrendingSection,
  drops: TrendingSection,
): TrendingPlayers {
  return { query: { lookbackHours: 24, limit: 25 }, adds, drops };
}

function mockResult(
  result: Partial<{
    data: TrendingPlayers;
    isPending: boolean;
    isError: boolean;
  }>,
) {
  useTrendingPlayers.mockReturnValue({
    data: undefined,
    isPending: false,
    isError: false,
    ...result,
  });
}

function renderPage() {
  return render(
    <MemoryRouter>
      <TrendingPlayersPage />
    </MemoryRouter>,
  );
}

beforeEach(() => {
  useTrendingPlayers.mockReset();
});

afterEach(() => {
  vi.clearAllMocks();
});

describe("TrendingPlayersPage", () => {
  it("shows a loading state while trending activity is pending", () => {
    mockResult({ isPending: true });
    renderPage();
    expect(screen.getByText(/loading trending activity/i)).toBeInTheDocument();
  });

  it("shows an error state when the query fails", () => {
    mockResult({ isError: true });
    renderPage();
    expect(
      screen.getByText(/could not load trending activity/i),
    ).toBeInTheDocument();
  });

  it("renders Adds and Drops as separate sections with activity counts", () => {
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ playerId: "a1", fullName: "Add Guy" }),
        activityCount: 4200,
      }),
    ]);
    const drops = makeSection("drop", [
      makeTrendingPlayer({
        player: makePlayer({ playerId: "d1", fullName: "Drop Guy" }),
        activityCount: 1500,
      }),
    ]);
    mockResult({ data: makeData(adds, drops) });
    renderPage();

    const addSection = screen.getByRole("region", { name: /adds/i });
    const dropSection = screen.getByRole("region", { name: /drops/i });
    expect(within(addSection).getByText("Add Guy")).toBeInTheDocument();
    expect(within(addSection).getByText("4200")).toBeInTheDocument();
    expect(within(dropSection).getByText("Drop Guy")).toBeInTheDocument();
    expect(within(dropSection).getByText("1500")).toBeInTheDocument();
    // Separation: an add is not rendered inside the drops region.
    expect(within(dropSection).queryByText("Add Guy")).not.toBeInTheDocument();
  });

  it("links each player to its detail view", () => {
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ playerId: "abc 123", fullName: "Link Guy" }),
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();

    const link = screen.getByRole("link", { name: /link guy/i });
    expect(link).toHaveAttribute("href", "/player?playerId=abc%20123");
  });

  it("filters by player name", async () => {
    const user = userEvent.setup();
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ playerId: "a1", fullName: "Josh Jacobs" }),
      }),
      makeTrendingPlayer({
        player: makePlayer({ playerId: "a2", fullName: "Bijan Robinson" }),
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();

    await user.type(screen.getByPlaceholderText(/find a player/i), "bijan");
    expect(screen.getByText("Bijan Robinson")).toBeInTheDocument();
    expect(screen.queryByText("Josh Jacobs")).not.toBeInTheDocument();
  });

  it("filters by position", async () => {
    const user = userEvent.setup();
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({
          playerId: "a1",
          fullName: "RB Guy",
          position: "RB",
        }),
      }),
      makeTrendingPlayer({
        player: makePlayer({
          playerId: "a2",
          fullName: "WR Guy",
          position: "WR",
        }),
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();

    await user.click(screen.getByRole("combobox", { name: /position/i }));
    await user.click(await screen.findByRole("option", { name: "WR" }));

    expect(screen.getByText("WR Guy")).toBeInTheDocument();
    expect(screen.queryByText("RB Guy")).not.toBeInTheDocument();
  });

  it("filters by availability", async () => {
    const user = userEvent.setup();
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ playerId: "a1", fullName: "Free Guy" }),
        ownership: makeOwnership({ availability: "available" }),
      }),
      makeTrendingPlayer({
        player: makePlayer({ playerId: "a2", fullName: "Owned Guy" }),
        ownership: makeOwnership({
          availability: "owned",
          ownedLeagues: 3,
          checkedLeagues: 3,
        }),
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();

    await user.click(screen.getByRole("combobox", { name: /availability/i }));
    await user.click(await screen.findByRole("option", { name: "Available" }));

    expect(screen.getByText("Free Guy")).toBeInTheDocument();
    expect(screen.queryByText("Owned Guy")).not.toBeInTheDocument();
  });

  it("re-queries when the lookback window changes", async () => {
    const user = userEvent.setup();
    mockResult({
      data: makeData(makeSection("add", []), makeSection("drop", [])),
    });
    renderPage();

    expect(useTrendingPlayers).toHaveBeenCalledWith(24);

    await user.click(screen.getByRole("combobox", { name: /lookback/i }));
    await user.click(await screen.findByRole("option", { name: /7 days/i }));

    expect(useTrendingPlayers).toHaveBeenLastCalledWith(168);
  });

  it("shows an empty state when a section has no matching players", () => {
    mockResult({
      data: makeData(makeSection("add", []), makeSection("drop", [])),
    });
    renderPage();
    expect(screen.getAllByText(/no trending/i).length).toBeGreaterThan(0);
  });

  it("surfaces a stale indicator for degraded data", () => {
    const adds = makeSection("add", [makeTrendingPlayer()], {
      isStale: true,
      message: "Showing stale data.",
    });
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();
    expect(screen.getByText(/showing stale data/i)).toBeInTheDocument();
  });

  it("surfaces an unavailable message when a signal is unavailable", () => {
    const drops = makeSection("drop", [], {
      isUnavailable: true,
      message: "Drops signal unavailable.",
    });
    mockResult({ data: makeData(makeSection("add", []), drops) });
    renderPage();
    expect(screen.getByText(/drops signal unavailable/i)).toBeInTheDocument();
  });

  it("reports omitted results for a partial section", () => {
    const adds = makeSection("add", [makeTrendingPlayer()], {
      isPartial: true,
      omittedCount: 3,
    });
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();
    expect(screen.getByText(/3 result/i)).toBeInTheDocument();
    expect(screen.getByText(/omitted/i)).toBeInTheDocument();
  });

  it("renders a compact ownership summary with availability and league counts", () => {
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ fullName: "Owned Guy" }),
        ownership: makeOwnership({
          availability: "owned",
          ownedLeagues: 2,
          checkedLeagues: 3,
        }),
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();
    expect(screen.getByText("Owned")).toBeInTheDocument();
    expect(screen.getByText(/2\/3 leagues/i)).toBeInTheDocument();
  });

  it("treats a null ownership summary as Unknown", () => {
    const adds = makeSection("add", [
      makeTrendingPlayer({
        player: makePlayer({ fullName: "Mystery Guy" }),
        ownership: null,
      }),
    ]);
    mockResult({ data: makeData(adds, makeSection("drop", [])) });
    renderPage();
    expect(screen.getByText("Unknown")).toBeInTheDocument();
  });
});
