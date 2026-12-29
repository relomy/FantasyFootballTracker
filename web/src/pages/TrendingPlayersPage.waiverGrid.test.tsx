// Market's Waiver ranks grid: tabs, cells by League availability, leagues and Expert panels.
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { makeData, makeSection } from "@/test/marketFixtures";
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
  unchecked,
  unmatched,
  waivers,
} from "@/test/waiverRanksPage";
import type * as apiClient from "@/lib/apiClient";
import type { ExpertPanel } from "@/types/dtos";

const getWaiverRanks = vi.fn<typeof apiClient.getWaiverRanks>();
const getRosters = vi.fn<typeof apiClient.getRosters>();
vi.mock("@/lib/apiClient", () => ({
  getNextMatchup: () => Promise.resolve({ nextMatchup: null }),
  getWaiverRanks: (...a: Parameters<typeof apiClient.getWaiverRanks>) =>
    getWaiverRanks(...a),
  getLeagues: () => Promise.resolve(LEAGUES),
  getTrendingPlayers: () =>
    Promise.resolve(makeData(makeSection("add", []), makeSection("drop", []))),
  getRosters: (...a: Parameters<typeof apiClient.getRosters>) =>
    getRosters(...a),
}));

const RANKS = ready([
  ranking("RB", [
    entry("RB1", "Ada Addable", [free, waivers, taken]),
    entry("RB2", "Wes Waiting", [taken, waivers, noSlot], "O"),
    entry("RB3", "Mo Mine", [taken, unchecked, taken]),
    entry("RB4", "Uma Unchecked", [taken, unchecked, noSlot]),
    entry("RB5", "Tam Taken", [taken, taken, noSlot]),
    entry("RB6", "Nia Noslot", [noSlot, noSlot, noSlot]),
    unmatched("RB7", "Remy Offbook"),
  ]),
  ranking("TE", [entry("TE1", "Marvin Longfellow-Stone Jr.", [free])]),
]);
const PROS = ready([ranking("RB", [entry("RB1", "Pia Pros", [free])])], {
  panel: "fantasyPros",
});

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-05T20:00:00Z") });
  localStorage.clear();
  window.scrollTo = vi.fn();
  getRosters
    .mockReset()
    .mockImplementation((_, leagueId) =>
      Promise.resolve(
        rosterWith(leagueId, leagueId === "L1" ? ["Mo Mine"] : []),
      ),
    );
  getWaiverRanks
    .mockReset()
    .mockImplementation((panel: ExpertPanel) =>
      Promise.resolve(panel === "fantasyPros" ? PROS : RANKS),
    );
});

afterEach(() => {
  vi.useRealTimers();
});

const group = (name: string) => screen.getByRole("group", { name });
const press = (within_: string, name: string) =>
  userEvent.click(within(group(within_)).getByRole("button", { name }));
const column = (position: string) =>
  screen.findByRole("region", { name: position });
const cells = async (position: string) =>
  within(await column(position)).getAllByRole("listitem");
// What a screen reader says for each cell.
const said = async (position: string) =>
  (await cells(position)).map(
    (li) => li.querySelector(".sr-only")?.textContent,
  );
const tones = async (position: string) =>
  (await cells(position)).map((li) =>
    li.querySelector("[data-state]")?.getAttribute("data-state"),
  );

describe("Market tabs", () => {
  it("are Waiver ranks, Rising and Falling, opening on Waiver ranks", async () => {
    renderMarket();

    expect(
      within(group("View"))
        .getAllByRole("button")
        .map((b) => [b.textContent, b.getAttribute("aria-pressed")]),
    ).toEqual([
      ["Waiver ranks", "true"],
      ["Rising", "false"],
      ["Falling", "false"],
    ]);
    expect(await column("RB")).toBeInTheDocument();
    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
    expect(
      screen.queryByRole("group", { name: "Lookback" }),
    ).not.toBeInTheDocument();
  });
});

const key = () =>
  within(screen.getByRole("list", { name: "Key" }))
    .getAllByRole("listitem")
    .map((li) => li.textContent);
describe("Waiver ranks grid cells", () => {
  it("say the full name, Waiver rank and state, and open their details", async () => {
    renderMarket();

    expect(await said("RB")).toEqual([
      "Ada Addable, RB1, add now",
      "Wes Waiting, RB2, Out, on waivers until Wed",
      "Mo Mine, RB3, yours",
      "Uma Unchecked, RB4, couldn't check",
      "Tam Taken, RB5, taken",
      "Nia Noslot, RB6, no roster slot",
      "Remy Offbook, RB7, couldn't check, not matched",
    ]);
    expect(
      screen.getByRole("button", { name: "Ada Addable, RB1, add now" }),
    ).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  it("show the short name, then rank, injury code and waiver day", async () => {
    renderMarket();

    const seen = (await cells("RB")).map((li) =>
      [...li.querySelectorAll("[aria-hidden]")].map((e) => e.textContent),
    );
    expect(seen.slice(0, 2)).toEqual([
      ["Addable", "1"],
      ["Waiting", "2 · O · Wed"],
    ]);
    expect(seen[6]).toEqual(["Offbook", "7 · no match"]);
    expect((await cells("TE"))[0]).toHaveTextContent("Longfellow-Stone1");
  });

  it("take the best state across all leagues", async () => {
    renderMarket();

    await screen.findByRole("button", { name: /Mo Mine, RB3, yours/ });
    expect(await tones("RB")).toEqual([
      "freeAgent",
      "waivers",
      "mine",
      "unknown",
      "owned",
      "noRosterSlot",
      "unknown",
    ]);
  });

  it("don't say taken when it couldn't check whether the player is yours", async () => {
    getRosters.mockRejectedValue(new Error("down"));
    renderMarket();
    expect(
      await screen.findByRole("button", {
        name: /Mo Mine, RB3, couldn't check/,
      }),
    ).toBeInTheDocument();
    expect(key()).toContain("Couldn't check");
  });

  it("take one league's own state when it is chosen", async () => {
    renderMarket();
    await column("RB");

    await press("League", "Beta Bros");

    expect(await tones("RB")).toEqual([
      "waivers",
      "waivers",
      "unknown",
      "unknown",
      "owned",
      "noRosterSlot",
      "unknown",
    ]);
    expect((await said("RB"))[0]).toBe(
      "Ada Addable, RB1, on waivers until Wed",
    );
    // A league that sent no verdict was not checked.
    expect(await tones("TE")).toEqual(["unknown"]);
  });

  it("are explained by a key, which names Couldn't check only when a cell needs it", async () => {
    renderMarket();
    await column("RB");

    expect(key()).toEqual([
      "Add now",
      "On waivers",
      "Yours",
      "Taken or no slot",
      "Couldn't check",
    ]);
    await press("Expert panel", "FantasyPros");
    await screen.findByText("Pros");
    expect(key()).toEqual([
      "Add now",
      "On waivers",
      "Yours",
      "Taken or no slot",
    ]);
  });
});

describe("Waiver ranks Expert panels", () => {
  it("opens on Footballers and fetches FantasyPros only when chosen", async () => {
    renderMarket();
    await column("RB");

    expect(
      within(group("Expert panel"))
        .getAllByRole("button")
        .map((b) => [b.textContent, b.getAttribute("aria-pressed")]),
    ).toEqual([
      ["Footballers", "true"],
      ["FantasyPros", "false"],
    ]);
    expect(getWaiverRanks.mock.calls.map(([p]) => p)).toEqual([
      "fantasyFootballers",
    ]);

    await press("Expert panel", "FantasyPros");

    expect(await screen.findByText("Pros")).toBeInTheDocument();
    expect(screen.queryByText("Addable")).not.toBeInTheDocument();
    expect(window.scrollTo).toHaveBeenCalledWith(0, 0);
  });

  it("does not remember the panel once Waiver ranks is left", async () => {
    renderMarket();
    await press("Expert panel", "FantasyPros");

    await press("View", "Rising");
    await press("View", "Waiver ranks");

    expect(
      within(group("Expert panel")).getByRole("button", {
        name: "Footballers",
      }),
    ).toHaveAttribute("aria-pressed", "true");
  });
});
