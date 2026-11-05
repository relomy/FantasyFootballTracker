import { beforeEach, describe, expect, it, vi } from "vitest";
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import * as api from "@/lib/apiClient";
import {
  LEAGUES,
  owned,
  ownership,
  player,
  renderPlayers,
  trending,
  trendingItem,
} from "./testData";

vi.mock("@/lib/apiClient");
const mocked = vi.mocked(api);

const freeIn = (...ids: string[]) =>
  ids.map((leagueId) => ({
    provider: leagueId === "L3" ? "yahoo" : "sleeper",
    leagueId,
    leagueName: leagueId,
    teamName: null,
  }));

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
  mocked.getLeagues.mockResolvedValue(LEAGUES);
  mocked.getTrendingPlayers.mockResolvedValue(trending([], []));
  mocked.suggestPlayers.mockResolvedValue([]);
  mocked.getOwnership.mockImplementation(async (id) => ownership(id, {}));
  mocked.getPlayer.mockImplementation(async (id) => player(id));
});

describe("Players: empty state", () => {
  it("lists trending players who are free in your leagues under Worth a look", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(
      trending(
        [
          trendingItem("a1", 4200, { availableIn: freeIn("L1", "L2") }),
          trendingItem("a2", 900, { availability: "owned" }),
        ],
        [],
      ),
    );
    renderPlayers();
    const section = (await screen.findByText("Worth a look")).closest(
      "section",
    )!;
    expect(await within(section).findByText("Player a1")).toBeInTheDocument();
    expect(within(section).queryByText("Player a2")).not.toBeInTheDocument();
    expect(within(section).getByText("Free in 2 of 3")).toBeInTheDocument();
  });

  it("lists only dropped players that ownedByMe says are on your roster", async () => {
    const ownedIn = freeIn("L1");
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
      ownership(id, { L1: owned("My Team", id === "d1") }),
    );
    renderPlayers();
    const section = (await screen.findByText("Being dropped")).closest(
      "section",
    )!;
    expect(await within(section).findByText("Player d1")).toBeInTheDocument();
    expect(within(section).queryByText("Player d2")).not.toBeInTheDocument();
  });

  it("uses the Viewing as team pick to find your dropped players", async () => {
    localStorage.setItem("fft-viewing-as:sleeper:L1", "t-mine");
    const ownedIn = freeIn("L1");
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
    const section = (await screen.findByText("Being dropped")).closest(
      "section",
    )!;
    expect(await within(section).findByText("Player d1")).toBeInTheDocument();
    expect(within(section).queryByText("Player d2")).not.toBeInTheDocument();
    expect(screen.queryByText(/no team identity/i)).not.toBeInTheDocument();
  });

  it("does not claim 'none' when nobody is identified as me", async () => {
    mocked.getTrendingPlayers.mockResolvedValue(
      trending([], [trendingItem("d2", 2000, { ownedIn: freeIn("L1") })]),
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
      trending([], [trendingItem("d2", 2000, { ownedIn: freeIn("L1") })]),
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
      trending([], [trendingItem("d2", 2000, { ownedIn: freeIn("L1") })]),
    );
    mocked.getOwnership.mockRejectedValue(new Error("boom"));
    renderPlayers();
    expect(
      await screen.findByText(/could not check your rosters/i),
    ).toHaveTextContent(/can.t tell/i);
    expect(screen.queryByText(/none of your players/i)).not.toBeInTheDocument();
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

describe("Players: results", () => {
  beforeEach(() => {
    mocked.suggestPlayers.mockResolvedValue([
      player("s1", { fullName: "Jaylen Waddle" }),
    ]);
    mocked.getOwnership.mockImplementation(async (id) =>
      ownership(id, { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
  });

  it("shows free, rostered-by-team and mine per league", async () => {
    renderPlayers();
    await userEvent.type(screen.getByRole("searchbox"), "jay");
    const row = (await screen.findByText("Jaylen Waddle")).closest("li")!;
    expect(await within(row).findByText("Gridiron Gang")).toBeInTheDocument();
    expect(within(row).getByText("Free")).toBeInTheDocument();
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
  it("shows enrichment and where the player is free across your leagues", async () => {
    mocked.getPlayer.mockResolvedValue(
      player("p1", {
        injuryStatus: "Questionable",
        byeWeek: 9,
        age: 24,
        yearsExperience: 0,
      }),
    );
    mocked.getOwnership.mockResolvedValue(
      ownership("p1", { L2: owned("Gridiron Gang"), L3: owned("Me FC", true) }),
    );
    renderPlayers("/player?playerId=p1");
    expect(await screen.findByText("Questionable")).toBeInTheDocument();
    expect(screen.getByText("9")).toBeInTheDocument();
    expect(screen.getByText("24")).toBeInTheDocument();
    expect(screen.getByText("Rookie")).toBeInTheDocument();
    expect(await screen.findByText(/free in 1 of 3/i)).toBeInTheDocument();
    expect(screen.getByText("On your roster")).toBeInTheDocument();
    expect(screen.getByText("Gridiron Gang")).toBeInTheDocument();
  });
});
