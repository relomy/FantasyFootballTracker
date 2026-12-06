import { assert, beforeEach, describe, expect, it, vi } from "vitest";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import * as api from "@/lib/apiClient";
import { closestOrThrow } from "@/test/dom";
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

const ref = (leagueId: string) => ({
  provider: leagueId === "L3" ? "yahoo" : "sleeper",
  leagueId,
  leagueName: leagueId,
});
const freeIn = (...ids: string[]) =>
  ids.map((leagueId) =>
    Object.assign(ref(leagueId), { state: "freeAgent" as const }),
  );
const onWaiversIn = (leagueId: string, waiverClearsAt?: string) => ({
  ...ref(leagueId),
  state: "onWaivers" as const,
  waiverClearsAt,
});
const rosteredIn = (...ids: string[]) =>
  ids.map((leagueId) =>
    Object.assign(ref(leagueId), { teamName: null, teamId: null }),
  );

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getTrendingPlayers.mockResolvedValue(trending([], []));
  mocked.suggestPlayers.mockResolvedValue([]);
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
  mocked.getPlayer.mockImplementation(async (id) => player(id));
  // Every league has these two teams; none is owned-by-me unless a test says so.
  mocked.getRosters.mockImplementation(async (_provider, leagueId) =>
    roster(leagueId, ["t-mine", "t-other"]),
  );
});

/** Dropped players d1 (on t-mine) and d2 (on t-other), both rostered in L1. */
function dropsOnL1(entryOwnedByMe = false) {
  const ownedIn = rosteredIn("L1");
  mocked.getTrendingPlayers.mockResolvedValue(
    trending(
      [],
      [
        trendingItem("d1", 3000, { ownedIn }),
        trendingItem("d2", 2000, { ownedIn }),
      ],
    ),
  );
  mocked.getOwnership.mockImplementation(async (id) =>
    ownership(id, {
      L1: {
        ...owned("Team", entryOwnedByMe && id === "d1"),
        teamId: id === "d1" ? "t-mine" : "t-other",
      },
    }),
  );
}

/** In L3 the server marks the owning team "t" owned-by-me, so it is the Viewing-as team. */
function mineInL3() {
  mocked.getRosters.mockImplementation(async (_p, leagueId) =>
    roster(leagueId, ["t", "t-other"], leagueId === "L3" ? "t" : undefined),
  );
}

async function beingDropped() {
  return closestOrThrow(await screen.findByText("Being dropped"), "section");
}

describe("Players: empty state", () => {
  it("lists trending players available in your leagues under Worth a look", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(
      trending(
        [
          trendingItem("a1", 4200, { availableIn: freeIn("L1", "L2") }),
          trendingItem("a2", 900, { headline: "owned" }),
        ],
        [],
      ),
    );
    renderPlayers();
    const section = closestOrThrow(
      await screen.findByText("Worth a look"),
      "section",
    );
    expect(await within(section).findByText("Player a1")).toBeInTheDocument();
    expect(within(section).queryByText("Player a2")).not.toBeInTheDocument();
    expect(
      within(section).getByText("Available in 2 of 3"),
    ).toBeInTheDocument();
  });

  it("keeps waiver targets in Worth a look, in trending order, labelled W · day", async () => {
    vi.stubEnv("TZ", "America/Los_Angeles");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
    try {
      mocked.getTrendingPlayers.mockResolvedValue(
        trending(
          [
            trendingItem("a1", 4200, {
              availableIn: [onWaiversIn("L1", "2026-12-07T08:00:00Z")],
            }),
            trendingItem("a2", 900, { availableIn: freeIn("L2") }),
          ],
          [],
        ),
      );
      renderPlayers();
      const section = closestOrThrow(
        await screen.findByText("Worth a look"),
        "section",
      );
      const names = await within(section).findAllByText(/^Player a/);
      expect(names.map((n) => n.textContent)).toEqual([
        "Player a1",
        "Player a2",
      ]);
      const [waiverName, freeName] = names;
      assert.isDefined(waiverName, "Worth a look needs a waiver row");
      assert.isDefined(freeName, "Worth a look needs a free agent row");
      const waiverRow = closestOrThrow(waiverName, "li");
      expect(within(waiverRow).getByText("W · Mon")).toBeVisible();
      expect(
        within(waiverRow).getByText("On waivers until Mon, Dec 7, 12:00 AM"),
      ).toHaveClass("sr-only");
      expect(
        within(closestOrThrow(freeName, "li")).getByText("Free agent"),
      ).toBeVisible();
    } finally {
      vi.useRealTimers();
      vi.unstubAllEnvs();
    }
  });

  it("lists only dropped players on the roster team marked owned-by-me", async () => {
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      roster(leagueId, ["t-mine", "t-other"], "t-mine"),
    );
    dropsOnL1(true);
    renderPlayers();
    const section = await beingDropped();
    expect(await within(section).findByText("Player d1")).toBeInTheDocument();
    expect(within(section).queryByText("Player d2")).not.toBeInTheDocument();
  });

  it("uses the Viewing as team pick to find your dropped players", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-mine");
    const ownedIn = rosteredIn("L1");
    mocked.getTrendingPlayers.mockResolvedValue(
      trending(
        [],
        [
          trendingItem("d1", 3000, { ownedIn }),
          trendingItem("d2", 2000, { ownedIn }),
        ],
      ),
    );
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, {
        L1: { ...owned("Mine"), teamId: id === "d1" ? "t-mine" : "t-other" },
      }),
    );
    renderPlayers();
    const section = await beingDropped();
    expect(await within(section).findByText("Player d1")).toBeInTheDocument();
    expect(within(section).queryByText("Player d2")).not.toBeInTheDocument();
    expect(screen.queryByText(/no team identity/i)).not.toBeInTheDocument();
  });

  it("does not claim 'none' when nobody is identified as me", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(
      trending([], [trendingItem("d2", 2000, { ownedIn: rosteredIn("L1") })]),
    );
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L1: owned("Other Team") }),
    );
    renderPlayers();
    const note = await screen.findByText(/we can.t tell which/i);
    expect(note).toHaveTextContent(/no team identity/i);
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
  });

  it("says none are being dropped when a team is picked but nothing matches", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-mine");
    mocked.getTrendingPlayers.mockResolvedValue(
      trending([], [trendingItem("d2", 2000, { ownedIn: rosteredIn("L1") })]),
    );
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L1: { ...owned("Other"), teamId: "t-other" } }),
    );
    renderPlayers();
    expect(
      await screen.findByText("None of your players are being dropped."),
    ).toBeInTheDocument();
    expect(screen.queryByText(/we can.t tell/i)).not.toBeInTheDocument();
  });

  it("says it can't tell when ownership requests fail", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(
      trending([], [trendingItem("d2", 2000, { ownedIn: rosteredIn("L1") })]),
    );
    mocked.getOwnership.mockRejectedValue(new Error("boom"));
    renderPlayers();
    expect(
      await screen.findByText(/could not check your rosters/i),
    ).toHaveTextContent(/can.t tell/i);
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
  });

  it("says it can't tell when a league's roster fails to load", async () => {
    mocked.getRosters.mockRejectedValue(new Error("boom"));
    dropsOnL1();
    renderPlayers();
    expect(
      await screen.findByText(/could not check your rosters/i),
    ).toBeInTheDocument();
  });

  it("says none are being dropped when there is nothing to check, even if rosters fail", async () => {
    mocked.getRosters.mockRejectedValue(new Error("boom"));
    renderPlayers();
    expect(
      await screen.findByText(
        "No rostered players are being dropped right now.",
      ),
    ).toBeInTheDocument();
    expect(
      screen.queryByText(/could not check your rosters/i),
    ).not.toBeInTheDocument();
  });

  it("states that only the first ten rostered drops are checked", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(trending([], []));
    renderPlayers();
    expect(await screen.findByText(/top 10 most-dropped/i)).toBeInTheDocument();
  });

  it("shows recents and clears them", async () => {
    localStorage.setItem(
      "fft:recentPlayers",
      JSON.stringify([{ playerId: "r1", fullName: "Remembered One" }]),
    );
    renderPlayers();
    expect(await screen.findByText("Remembered One")).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: /clear/i }));
    expect(screen.queryByText("Remembered One")).not.toBeInTheDocument();
  });
});

// Being dropped picks "mine" by the same Viewing-as rule as My team and Falling.
describe("Players: Being dropped follows Viewing as", () => {
  it("does not call a player yours when no Viewing as team resolves, even if ownership says owned-by-me", async () => {
    // No pick, and the roster marks no team owned-by-me: My team shows no team, so
    // Being dropped must not claim one either.
    dropsOnL1(true);
    renderPlayers();
    expect(await screen.findByText(/no team identity/i)).toBeInTheDocument();
    const section = await beingDropped();
    expect(within(section).queryByText("Player d1")).not.toBeInTheDocument();
  });

  it("ignores a stale pick and uses the roster's owned-by-me team, keeping the pick", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-gone");
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      roster(leagueId, ["t-mine", "t-other"], "t-mine"),
    );
    dropsOnL1();
    renderPlayers();
    const section = await beingDropped();
    expect(await within(section).findByText("Player d1")).toBeInTheDocument();
    expect(within(section).queryByText("Player d2")).not.toBeInTheDocument();
    expect(localStorage.getItem("fft-viewing-as:sleeper:L1")).toBe("t-gone");
  });

  it("does not say 'none' when the only pick is stale", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-gone");
    dropsOnL1();
    renderPlayers();
    expect(await screen.findByText(/no team identity/i)).toBeInTheDocument();
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
  });
});

describe("Players: results", () => {
  beforeEach(() => {
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle" }),
    ]);
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
    mineInL3();
  });

  it("shows free agent, rostered-by-team and mine per league", async () => {
    renderPlayers();
    await userEvent.type(screen.getByRole("searchbox"), "jay");
    const row = closestOrThrow(await screen.findByText("Jaylen Waddle"), "li");
    expect(await within(row).findByText("Gridiron Gang")).toBeInTheDocument();
    expect(within(row).getByText("Free agent")).toBeInTheDocument();
    expect(within(row).getByText("You")).toBeInTheDocument();
  });

  it("remembers a result once it is opened", async () => {
    renderPlayers();
    await userEvent.type(screen.getByRole("searchbox"), "jay");
    await userEvent.click(await screen.findByText("Jaylen Waddle"));
    expect(localStorage.getItem("fft:recentPlayers")).toContain("s1");
    await userEvent.click(
      screen.getByRole("button", { name: /clear search/i }),
    );
    expect(await screen.findByText("Recent")).toBeInTheDocument();
  });
});

describe("Players: deep link", () => {
  it("remembers a player opened straight from a link", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("s9", { fullName: "Linked Larry" }),
    );
    renderPlayers("/player?playerId=s9");
    await waitFor(() =>
      expect(localStorage.getItem("fft:recentPlayers")).toContain("s9"),
    );
    // The open list updates too, not just storage (#158 moved this off setState in an effect).
    const recent = closestOrThrow(await screen.findByText("Recent"), "section");
    expect(within(recent).getByText("Linked Larry")).toBeInTheDocument();
  });
});

describe("Players: no results", () => {
  it("explains what to try", async () => {
    renderPlayers();
    await userEvent.type(screen.getByRole("searchbox"), "zzzz");
    expect(await screen.findByText(/no players match/i)).toBeInTheDocument();
    expect(screen.getByText(/last name/i)).toBeInTheDocument();
  });
});

describe("Players: detail", () => {
  it("shows enrichment and where the player is available across your leagues", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", {
        injuryStatus: "Q", // the API sends the code; the page spells it out
        byeWeek: 9,
        age: 24,
        yearsExperience: 0,
      }),
    );
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
    mineInL3();
    renderPlayers("/player?playerId=p1");
    expect(await screen.findByText("Questionable")).toBeInTheDocument();
    expect(screen.getByLabelText("Bye week")).toHaveTextContent("Bye 9");
    expect(screen.getByText("24")).toBeInTheDocument();
    expect(screen.getByText("Rookie")).toBeInTheDocument();
    expect(await screen.findByText(/available in 1 of 3/i)).toBeInTheDocument();
    expect(await screen.findByText("On your roster")).toBeInTheDocument();
    expect(screen.getByText("Gridiron Gang")).toBeInTheDocument();
  });
});

it("detail omits an unknown bye",async () => {
  mocked.getPlayer.mockResolvedValue(player("p1", { byeWeek: null }));
  renderPlayers("/player?playerId=p1");
  await screen.findByText("Age");
  expect(screen.queryByLabelText("Bye week")).toBeNull();
});

describe("Players: detail per-league status", () => {
  it("shows waivers and no roster slot, leaving no-slot leagues out of the count", async () => {
    mocked.getOwnership.mockResolvedValue(
      ownership("k1", {
        L1: { leagueAvailability: { state: "onWaivers" } },
        L2: { leagueAvailability: { state: "noRosterSlot" } },
      }),
    );
    renderPlayers("/player?playerId=k1");
    expect(await screen.findByText("No roster slot")).toBeInTheDocument();
    expect(screen.getByText("W")).toBeInTheDocument();
    expect(screen.getByText("On waivers, clear time unknown")).toHaveClass(
      "sr-only",
    );
    expect(screen.getByText("Free agent")).toBeInTheDocument();
    expect(screen.getByText(/available in 2 of 2/i)).toBeInTheDocument();
  });
});

const resultRow = async () =>
  closestOrThrow(await screen.findByText("Jaylen Waddle"), "li");
const detail = async () =>
  closestOrThrow(await screen.findByText("In your leagues"), "section");

// The "You" chip names the Viewing-as team, not the entry's own ownedByMe flag.
describe("Players: 'You' follows Viewing as", () => {
  beforeEach(() => {
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle" }),
    ]);
    // Owned in L1 by t-mine, which the server also marks owned-by-me.
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, {
        L1: { ...owned("Mine FC", true), teamId: "t-mine" },
      }),
    );
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      roster(leagueId, ["t-mine", "t-other"], "t-mine"),
    );
  });

  it("moves the You chip in results and detail when Viewing as switches team", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-mine");
    const first = renderPlayers("/player?q=jay&playerId=s1");
    expect(
      await within(await resultRow()).findByText("You"),
    ).toBeInTheDocument();
    expect(
      await within(await detail()).findByText("On your roster"),
    ).toBeInTheDocument();
    first.unmount();

    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-other");
    renderPlayers("/player?q=jay&playerId=s1");
    const row = await resultRow();
    expect(await within(row).findByText("Mine FC")).toBeInTheDocument();
    expect(within(row).queryByText("You")).not.toBeInTheDocument();
    const panel = await detail();
    expect(await within(panel).findByText("Mine FC")).toBeInTheDocument();
    expect(within(panel).queryByText("On your roster")).not.toBeInTheDocument();
  });

  it("never guesses You when the roster fails, even if the server marks owned-by-me", async () => {
    mocked.getRosters.mockRejectedValue(new Error("boom"));
    renderPlayers("/player?q=jay&playerId=s1");
    const row = await resultRow();
    expect(await within(row).findByText("Mine FC")).toBeInTheDocument();
    expect(within(row).queryByText("You")).not.toBeInTheDocument();
    const panel = await detail();
    expect(await within(panel).findByText("Mine FC")).toBeInTheDocument();
    expect(within(panel).queryByText("On your roster")).not.toBeInTheDocument();
  });
});

const hurt = (id: string, injuryStatus: string) => player(id, { injuryStatus });
const badges = (el: HTMLElement) =>
  within(el)
    .queryAllByText(/^Injury: /)
    .map((b) => b.textContent);
const rowOf = async (name: string) =>
  closestOrThrow(await screen.findByText(name), "li");

describe("Players: injury badges", () => {
  it("badges injured search results and leaves healthy ones bare", async () => {
    mocked.suggestPlayers.mockResolvedValue([hurt("s1", "Q"), player("s2")]);
    renderPlayers();
    await userEvent.type(screen.getByRole("searchbox"), "pla");
    expect(badges(await rowOf("Player s1"))).toEqual(["Injury: Questionable"]);
    expect(badges(await rowOf("Player s2"))).toEqual([]);
  });

  it("badges injured trending players under Worth a look", async () => {
    const free = { availableIn: freeIn("L1") };
    mocked.getTrendingPlayers.mockResolvedValue(
      trending(
        [
          { ...trendingItem("a1", 900, free), player: hurt("a1", "O") },
          trendingItem("a2", 800, free),
        ],
        [],
      ),
    );
    renderPlayers();
    expect(badges(await rowOf("Player a1"))).toEqual(["Injury: Out"]);
    expect(badges(await rowOf("Player a2"))).toEqual([]);
  });

  it("badges injured players under Being dropped", async () => {
    mocked.getRosters.mockImplementation(async (_p, leagueId) =>
      roster(leagueId, ["t-mine", "t-other"], "t-mine"),
    );
    dropsOnL1(true);
    const t = await mocked.getTrendingPlayers();
    const [first] = t.drops.items;
    assert.isDefined(first, "dropsOnL1 fixture needs a drop");
    t.drops.items[0] = { ...first, player: hurt("d1", "IR") };
    mocked.getTrendingPlayers.mockResolvedValue(t);
    renderPlayers();
    const section = await beingDropped();
    const row = closestOrThrow(
      await within(section).findByText("Player d1"),
      "li",
    );
    expect(badges(row)).toEqual(["Injury: Injured reserve"]);
  });

  it("badges recents from the current catalog, not the stored copy", async () => {
    localStorage.setItem(
      "fft:recentPlayers",
      JSON.stringify([
        { playerId: "r1", fullName: "Remembered One" },
        { playerId: "r2", fullName: "Remembered Two" },
      ]),
    );
    mocked.getPlayer.mockImplementation(async (id) =>
      id === "r1" ? hurt(id, "D") : player(id),
    );
    renderPlayers();
    const row = await rowOf("Remembered One");
    await waitFor(() => expect(badges(row)).toEqual(["Injury: Doubtful"]));
    expect(badges(await rowOf("Remembered Two"))).toEqual([]);
  });
});
