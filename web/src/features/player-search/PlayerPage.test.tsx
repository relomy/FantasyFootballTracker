import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import * as api from "@/lib/apiClient";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import { entry, ranking, ready } from "@/test/waiverRanksPage";
import type { ExpertPanel, WaiverRanks } from "@/types/dtos";
import {
  LEAGUES,
  owned,
  ownership,
  player,
  renderPlayers,
  roster,
  trending,
  trendingItem,
} from "./testData";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getTrendingPlayers.mockResolvedValue(trending([], []));
  mocked.suggestPlayers.mockResolvedValue([]);
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
  mocked.getPlayer.mockImplementation(async (id) => player(id));
  mocked.getActivity.mockResolvedValue([]);
  mocked.getWaiverRanks.mockResolvedValue(ready([]));
  mocked.getRosters.mockImplementation(async (_p, leagueId) =>
    roster(leagueId, ["t", "t-other"], leagueId === "L1" ? "t" : undefined),
  );
});

const open = () => renderPlayers("/player?playerId=p1");

const region = (name: string) => screen.findByRole("region", { name });

const leagueRow = async (name: string) => {
  const list = await region("In your leagues");
  const row = within(list)
    .getAllByRole("listitem")
    .find((li) => within(li).queryByText(name));
  if (!row) throw new Error(`no row for ${name}`);
  return row;
};

const has = async (name: string, text: string) => {
  const row = await leagueRow(name);
  await waitFor(() => expect(row).toHaveTextContent(text));
  return row;
};

describe("Player page: header and facts", () => {
  it("shows the photo, name, injury and facts", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", {
        injuryStatus: "Q",
        age: 24,
        yearsExperience: 0,
        byeWeek: { state: "known", value: 9 },
      }),
    );
    const { container } = open();
    const name = await screen.findByRole("heading", { name: "Player p1" });
    expect(name.nextElementSibling).toHaveTextContent("WR SF, Questionable");
    expect(container.querySelector("header")).toHaveAttribute("data-pictured");
    expect(screen.getByText("24").closest("li")).toHaveTextContent("Age 24");
    expect(screen.getByText("Rookie")).toBeInTheDocument();
    expect(screen.getByText("9").closest("li")).toHaveTextContent("Bye week 9");
  });

  it.each([
    ["the photo fails to load", {}],
    ["the player has no NFL team", { nflTeam: "" }],
  ])("has a shorter header when %s", async (_why, over) => {
    mocked.getPlayer.mockResolvedValue(player("p1", over));
    const { container } = open();
    await screen.findByRole("heading", { name: "Player p1" });
    const img = container.querySelector("header img");
    if (img) fireEvent.error(img);
    expect(container.querySelector("header")).not.toHaveAttribute(
      "data-pictured",
    );
    expect(container.querySelector("header img")).toBeNull();
  });

  it.each(["readFailed", "teamUnmatched"] as const)(
    "says why a bye couldn't be read: %s",
    async (reason) => {
      mocked.getPlayer.mockResolvedValue(
        player("p1", { byeWeek: { state: "unknown", reason } }),
      );
      open();
      expect(
        await screen.findByText(BYE_REASON_LABEL[reason]),
      ).toBeInTheDocument();
    },
  );

  it("leaves out what a defense doesn't have", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", { position: "DEF", byeWeek: { state: "known", value: 7 } }),
    );
    open();
    await screen.findByText("7");
    expect(screen.queryByText(/^Age/)).not.toBeInTheDocument();
    expect(screen.queryByText(/in the NFL|Rookie/)).not.toBeInTheDocument();
  });

  it("says when the player couldn't be loaded", async () => {
    mocked.getPlayer.mockRejectedValue(new Error("boom"));
    open();
    expect(
      await screen.findByText("Couldn't load this player."),
    ).toBeInTheDocument();
  });
});

describe("Player page: in your leagues", () => {
  it("names each league's state, spot and button", async () => {
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", {
        L1: { ...owned("Me FC"), slot: "bench" },
        L2: { ...owned("Gridiron Gang"), slot: "reserve" },
      }),
    );
    open();
    const mine = await has("Alpha League", "On your team, on the bench");
    expect(within(mine).getByRole("link")).toHaveAttribute(
      "href",
      "https://sleeper.com/leagues/L1/team",
    );
    const theirs = await has("Beta Squad", "Gridiron Gang, in an IR spot");
    expect(within(theirs).queryByRole("link")).not.toBeInTheDocument();
    const free = await has("Gamma Gang", "Free agent, add now");
    expect(within(free).getByRole("link")).toHaveAttribute(
      "href",
      "https://sleeper.com/leagues/L3/players",
    );
  });

  it("says waivers, no slot and why one couldn't be checked, with a retry", async () => {
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", {
        L1: { leagueAvailability: { state: "onWaivers" } },
        L2: { leagueAvailability: { state: "noRosterSlot" } },
        L3: {
          leagueAvailability: { state: "unknown", reason: "unavailableLeague" },
        },
      }),
    );
    open();
    await has("Alpha League", "On waivers, day unknown");
    await has("Beta Squad", "No slot for wide receivers");
    await has("Gamma Gang", "Couldn't check: Sleeper didn't answer");
    mocked.getOwnership.mockResolvedValue(ownership("p1", {}));
    await userEvent.click(
      screen.getByRole("button", { name: "Try again: Gamma Gang" }),
    );
    await has("Gamma Gang", "Free agent, add now");
  });

  it("shows the other leagues while one league's roster is slow", async () => {
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      leagueId === "L2" ? new Promise(() => {}) : roster(leagueId, ["t"], "t"),
    );
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", { L1: owned("Me FC"), L2: owned("Gridiron Gang") }),
    );
    open();
    await has("Alpha League", "On your team");
    await has("Gamma Gang", "Free agent, add now");
    await has("Beta Squad", "Checking");
  });

  it("says who to drop under a league the player can be added to", async () => {
    mocked.getRosters.mockImplementation(async (_p, leagueId) => {
      const r = roster(leagueId, ["t"], "t");
      r.teams[0]?.players.push({
        ...player("d1", { fullName: "Bench Warmer" }),
        slot: "bench",
      });
      return r;
    });
    mocked.getTrendingPlayers.mockResolvedValue(
      trending([], [trendingItem("d1", 289_000, {})]),
    );
    open();
    await has("Alpha League", "Could drop Bench Warmer (dropped 289k");
  });
});

const windows = async () =>
  within(await region("Across Sleeper"))
    .getAllByRole("listitem")
    .map((li) => li.textContent);

describe("Player page: across Sleeper", () => {
  it("shows both counts, not in the top 100, and a failed window", async () => {
    mocked.getTrendingPlayers.mockImplementation(async (hours) => {
      if (hours === 168) throw new Error("boom");
      return hours === 4
        ? trending(
            [trendingItem("p1", 12_000, {})],
            [trendingItem("p1", 3_000, {})],
          )
        : trending([], []);
    });
    open();
    await waitFor(async () =>
      expect(await windows()).toEqual([
        "+12k12k added−3k3k dropped4 hours",
        "Not in the top 10024 hours",
        "Couldn't load7 days",
      ]),
    );
    expect(mocked.getTrendingPlayers.mock.calls.map((c) => c[1])).toContain(
      100,
    );
    expect(
      mocked.getTrendingPlayers.mock.calls.every((c) => c[1] === 100),
    ).toBe(true);
  });

  it("never says not in the top 100 when a list is unavailable", async () => {
    const down = trending([], []);
    down.drops.isUnavailable = true;
    mocked.getTrendingPlayers.mockResolvedValue(down);
    open();
    await waitFor(async () =>
      expect((await windows())[0]).toBe("Couldn't load4 hours"),
    );
  });
});

// "Player d1" sits on the bench of the user's team and is being dropped: the drop hint's player.
function benchADrop() {
  mocked.getRosters.mockImplementation(async (_p, leagueId) => {
    const read = roster(leagueId, ["t"], "t");
    read.teams[0]?.players.push({ ...player("d1"), slot: "bench" });
    return read;
  });
  mocked.getTrendingPlayers.mockResolvedValue(
    trending([], [trendingItem("d1", 5_000, {})]),
  );
}

describe("Player page: waiver ranks", () => {
  it.each([
    [false, "(dropped 5k this week). Still ranked."],
    [true, "(dropped 5k this week). Still ranked (may be out of date)."],
  ])(
    "says in a drop hint, stale %s, how old the rank is",
    async (isStale, text) => {
      benchADrop();
      mocked.getWaiverRanks.mockResolvedValue(
        ready([ranking("WR", [entry("WR9", "d1")], { isStale })]),
      );
      open();
      await has("Alpha League", `Could drop Player d1 ${text}`);
    },
  );

  it("leaves a drop hint unmarked when one panel's rank is fresh", async () => {
    benchADrop();
    mocked.getWaiverRanks.mockImplementation(async (panel: ExpertPanel) =>
      ready([
        ranking("WR", [entry("WR9", "d1")], {
          isStale: panel === "fantasyPros",
        }),
      ]),
    );
    open();
    await has("Alpha League", "(dropped 5k this week). Still ranked.");
  });

  it("holds a drop hint while the other panel could still rank them freshly", async () => {
    benchADrop();
    const other = Promise.withResolvers<WaiverRanks>();
    mocked.getWaiverRanks.mockImplementation(async (panel: ExpertPanel) =>
      panel === "fantasyPros"
        ? other.promise
        : ready([
            ranking("WR", [entry("WR9", "d1"), entry("WR3", "p1")], {
              isStale: true,
            }),
          ]),
    );
    open();
    // The stale answer is in once the page's own player shows their rank from it.
    await screen.findByText("WR3");
    const row = await leagueRow("Alpha League");
    expect(row).not.toHaveTextContent("Could drop");
    other.resolve(ready([]));
    await has("Alpha League", "Still ranked (may be out of date).");
  });

  it("shows each panel's rank, note, FAAB and page, each named", async () => {
    mocked.getWaiverRanks.mockImplementation(async (panel: ExpertPanel) =>
      ready([
        ranking("WR", [
          panel === "fantasyPros"
            ? { ...entry("WR9", "p1"), expertNote: "Pros say yes." }
            : {
                ...entry("WR7", "p1"),
                faabRange: { low: 3, high: 5 },
                playerPageUrl: "https://example.test/p1",
              },
        ]),
      ]),
    );
    open();
    const ranks = await region("Waiver ranks");
    await waitFor(() =>
      expect(ranks).toHaveTextContent("FantasyPros WR9, Footballers WR7"),
    );
    expect(ranks).toHaveTextContent("Suggested bid 3–5");
    expect(ranks).toHaveTextContent("Pros say yes.");
    expect(
      within(ranks).getByRole("link", { name: "Footballers page" }),
    ).toHaveAttribute("href", "https://example.test/p1");
  });

  it("says when neither panel ranks the player", async () => {
    open();
    expect(
      await screen.findByText("Not ranked by experts"),
    ).toBeInTheDocument();
  });
});

describe("Player page: on a phone", () => {
  const scrollTo = vi.fn();
  beforeEach(() => {
    scrollTo.mockReset();
    vi.stubGlobal("scrollTo", scrollTo);
    mocked.suggestPlayers.mockResolvedValue([player("p1")]);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("goes back to the same search and scroll place", async () => {
    renderPlayers("/player?q=play");
    const link = await screen.findByRole("link", { name: /Player p1/ });
    vi.stubGlobal("scrollY", 340);
    await userEvent.click(link);
    expect(scrollTo).toHaveBeenLastCalledWith(0, 0);
    await userEvent.click(
      await screen.findByRole("link", { name: "‹ Players" }),
    );
    expect(scrollTo).toHaveBeenLastCalledWith(0, 340);
    expect(screen.getByRole("searchbox")).toHaveValue("play");
    expect(
      screen.queryByRole("link", { name: "‹ Players" }),
    ).not.toBeInTheDocument();
  });

  it("leaves a linked player for the list", async () => {
    open();
    await userEvent.click(
      await screen.findByRole("link", { name: "‹ Players" }),
    );
    expect(
      await screen.findByText(
        "Search any NFL player to see where you can get them.",
      ),
    ).toBeInTheDocument();
  });
});
