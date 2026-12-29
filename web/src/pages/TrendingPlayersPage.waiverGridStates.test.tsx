// Every state of the Waiver ranks grid other than a fresh full one: each says what happened.
import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { makeData, makeSection } from "@/test/marketFixtures";
import {
  LEAGUES,
  entry,
  ranking,
  ready,
  renderMarket,
  rosterWith,
} from "@/test/waiverRanksPage";
import type * as apiClient from "@/lib/apiClient";
import type { ExpertPanel, WaiverRanks } from "@/types/dtos";

const getWaiverRanks = vi.fn<typeof apiClient.getWaiverRanks>();
const getLeagues = vi.fn<typeof apiClient.getLeagues>();
const getRosters = vi.fn<typeof apiClient.getRosters>();
vi.mock("@/lib/apiClient", () => ({
  getNextMatchup: () => Promise.resolve({ nextMatchup: null }),
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getLeagues: (...a: Parameters<typeof apiClient.getLeagues>) =>
    getLeagues(...a),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: (...a: Parameters<typeof apiClient.getRosters>) =>
    getRosters(...a),
}));

const PROS = ready([ranking("RB", [entry("RB1", "Pia Pros")])], {
  panel: "fantasyPros",
});

/** The Footballers answer (the panel Market opens on), and FantasyPros'. */
function answer(footballers: WaiverRanks, pros: WaiverRanks = PROS) {
  getWaiverRanks.mockImplementation((panel: ExpertPanel) =>
    Promise.resolve(panel === "fantasyPros" ? pros : footballers),
  );
}

beforeEach(() => {
  localStorage.clear();
  window.scrollTo = vi.fn();
  getWaiverRanks.mockReset();
  getLeagues.mockReset().mockResolvedValue(LEAGUES);
  getRosters
    .mockReset()
    .mockImplementation((_, leagueId) =>
      Promise.resolve(rosterWith(leagueId, [])),
    );
});

const column = (position: string) =>
  screen.findByRole("region", { name: position });
const heading = (name: string) => screen.findByRole("heading", { name });
const button = (name: string) => screen.getByRole("button", { name });
const panel = "fantasyFootballers";

describe("Waiver ranks with no team picked", () => {
  it("asks for one above the grid", async () => {
    getRosters.mockImplementation((_, leagueId) =>
      Promise.resolve({ ...rosterWith(leagueId, []), teams: [] }),
    );
    answer(PROS);
    renderMarket();

    expect(
      await screen.findByText(/to see which of these are yours\./),
    ).toHaveTextContent("Pick your team in");
  });
});

describe("Waiver ranks with no ranks at all", () => {
  it("says the week is not out, and offers the other panel when it has ranks", async () => {
    answer({ panel, state: "notPublished", week: 14 });
    renderMarket();

    expect(
      await heading("Footballers haven't published week 14 yet"),
    ).toBeInTheDocument();
    expect(
      await screen.findByText(
        "Their ranks will show here once they're out. Meanwhile, FantasyPros has theirs, and Rising shows who people are adding.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("region")).not.toBeInTheDocument();

    await userEvent.click(button("See FantasyPros"));
    expect(await screen.findByText("Pros")).toBeInTheDocument();
  });

  it("does not claim the other panel has ranks when it has none", async () => {
    answer(
      { panel, state: "notPublished", week: 14 },
      { panel: "fantasyPros", state: "unavailable" },
    );
    renderMarket();

    expect(
      await screen.findByText(
        "Their ranks will show here once they're out. Meanwhile, Rising shows who people are adding.",
      ),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "See FantasyPros" }),
    ).not.toBeInTheDocument();
    await userEvent.click(button("See Rising"));
    expect(button("Rising")).toHaveAttribute("aria-pressed", "true");
  });

  it("says it is the offseason", async () => {
    answer({ panel, state: "offseason" });
    renderMarket();

    expect(
      await heading("No waiver ranks until the season starts"),
    ).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("names the FantasyPros key when FantasyPros is not configured", async () => {
    answer(ready([]), { panel: "fantasyPros", state: "notConfigured" });
    renderMarket();
    await userEvent.click(button("FantasyPros"));

    expect(
      await heading("Waiver ranks are not configured"),
    ).toBeInTheDocument();
    expect(
      screen.getByText("Set FantasyPros:ApiKey to turn them on."),
    ).toBeInTheDocument();
  });

  it.each(["unavailable", "notConfigured"] as const)(
    "says Footballers could not be loaded when %s, with a way to try again",
    async (state) => {
      answer({ panel, state } as WaiverRanks);
      renderMarket();

      expect(await heading("Couldn't load waiver ranks")).toBeInTheDocument();
      expect(screen.queryByText(/ApiKey/)).not.toBeInTheDocument();

      answer(ready([ranking("RB", [entry("RB1", "Fay Back")])]));
      await userEvent.click(button("Try again"));
      expect(await screen.findByText("Back")).toBeInTheDocument();
    },
  );

  it.each([
    ["ranks", getWaiverRanks],
    ["configured leagues", getLeagues],
  ])("shows an alert when the %s cannot be read", async (_, read) => {
    answer(ready([]));
    read.mockRejectedValue(new Error("502"));
    renderMarket();

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Couldn't load waiver ranks",
    );
    expect(button("Try again")).toBeInTheDocument();
  });

  it("shows a loading state while the ranks are pending", () => {
    getWaiverRanks.mockReturnValue(new Promise(() => {}));
    renderMarket();

    expect(screen.getByText(/loading waiver ranks/i)).toBeInTheDocument();
  });
});

const rb = () => ranking("RB", [entry("RB1", "Fay Back")], { isStale: true });

describe("Waiver ranks old or partly missing", () => {
  it("says they are old, when they were last updated and which position never loaded", async () => {
    answer(
      ready([rb(), { position: "TE", state: "unavailable" }], {
        isStale: true,
      }),
    );
    renderMarket();

    expect(await heading("These are week 13 ranks")).toBeInTheDocument();
    expect(
      screen.getByText(
        /^We couldn't refresh them\. Last updated \w+day.* at .*\. Tight ends didn't load at all\.$/,
      ),
    ).toBeInTheDocument();
    expect(await column("TE")).toHaveTextContent("Didn't load");
    expect(button("Try again")).toBeInTheDocument();
  });

  it("names the positions that are old when others are fresh", async () => {
    answer(
      ready([rb(), ranking("WR", [entry("WR1", "Wes Wide")])], {
        isStale: true,
      }),
    );
    renderMarket();

    expect(
      await screen.findByText(/^We couldn't refresh running backs\./),
    ).toBeInTheDocument();
  });

  it("tells a failed position, an unpublished one and an empty one apart", async () => {
    answer(
      ready([
        { position: "QB", state: "notPublished" },
        { position: "TE", state: "unavailable" },
        ranking("DST", []),
      ]),
    );
    renderMarket();

    expect(await column("QB")).toHaveTextContent("Not out yet");
    expect(await column("TE")).toHaveTextContent("Didn't load");
    expect(await column("DST")).toHaveTextContent("None ranked");
    expect(screen.getByText("Tight ends didn't load.")).toBeInTheDocument();
    expect(await heading("Some ranks didn't load")).toBeInTheDocument();
  });

  it("shows no notice on fresh ranks", async () => {
    answer(ready([ranking("RB", [entry("RB1", "Fay Back")])]));
    renderMarket();

    expect(await column("RB")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Try again" }),
    ).not.toBeInTheDocument();
  });

  it("states where FantasyPros' list is cut, never Footballers'", async () => {
    const cut = [
      ranking("RB", [entry("RB1", "Fay Back")], { totalRanked: 42 }),
    ];
    answer(ready(cut), ready(cut, { panel: "fantasyPros" }));
    renderMarket();
    const grid = await column("RB");
    expect(screen.queryByText(/top \d/i)).not.toBeInTheDocument();
    expect(within(grid).getAllByRole("listitem")).toHaveLength(1);

    await userEvent.click(button("FantasyPros"));

    expect(
      await screen.findByText("FantasyPros list cut: RB top 1 of 42."),
    ).toBeInTheDocument();
  });
});
