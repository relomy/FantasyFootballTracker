import { beforeEach, describe, expect, it, vi } from "vitest";
import { waitFor } from "@testing-library/react";
import * as api from "@/lib/apiClient";
import { renderWithProviders } from "@/test/renderWithProviders";
import { entry, ranking, ready } from "@/test/waiverRanksPage";
import type { ExpertPanel, WaiverRanks } from "@/types/dtos";
import { ExpertRanksLine } from "./ExpertRanksLine";

vi.mock("@/lib/apiClient");
const getWaiverRanks = vi.mocked(api.getWaiverRanks);

const ranked = (rank: string) => ready([ranking("WR", [entry(rank, "p1")])]);
const none = () => ready([ranking("WR", [])]);
const down = () => Promise.reject(new Error("down"));
const never = () => new Promise<WaiverRanks>(() => {});

const early = (): WaiverRanks => ({
  panel: "fantasyPros",
  state: "notPublished",
  week: 1,
});
const off = (): WaiverRanks => ({ panel: "fantasyPros", state: "offseason" });
const noKey = (): WaiverRanks => ({
  panel: "fantasyPros",
  state: "notConfigured",
});
const listNotOut = () => ready([{ position: "WR", state: "notPublished" }]);

type Answer = () => WaiverRanks | Promise<WaiverRanks>;

function line(pros: Answer, footballers: Answer) {
  getWaiverRanks.mockImplementation(async (panel: ExpertPanel) =>
    panel === "fantasyPros" ? pros() : footballers(),
  );
  return renderWithProviders(
    <ExpertRanksLine player={{ playerId: "p1", position: "WR" }} />,
  ).container;
}

beforeEach(() => {
  getWaiverRanks.mockReset();
});

describe("ExpertRanksLine", () => {
  it.each<[string, Answer, Answer, string]>([
    [
      "both rank",
      () => ranked("WR9"),
      () => ranked("WR7"),
      "FantasyPros WR9, Footballers WR7",
    ],
    [
      "one is stale",
      () => ready([ranking("WR", [entry("WR9", "p1")], { isStale: true })]),
      () => ranked("WR7"),
      "FantasyPros WR9 (may be out of date), Footballers WR7",
    ],
    ["one ranks", none, () => ranked("WR7"), "Footballers WR7"],
    [
      "one failed",
      () => ranked("WR9"),
      down,
      "FantasyPros WR9, couldn't check Footballers",
    ],
    ["neither ranks", none, none, "Not ranked by experts"],
    ["one failed, one has no rank", down, none, "Couldn't check FantasyPros"],
    ["both failed", down, down, "Couldn't check FantasyPros or Footballers"],
    ["neither is out", early, listNotOut, "Expert ranks not out yet"],
    ["it is the offseason", off, off, "No expert ranks in the offseason"],
    [
      "one is not out",
      early,
      () => ranked("WR7"),
      "Footballers WR7, FantasyPros not out yet",
    ],
    [
      "one has no key",
      noKey,
      () => ranked("WR7"),
      "Footballers WR7, FantasyPros not set up",
    ],
    [
      "one is in its offseason",
      off,
      () => ranked("WR7"),
      "Footballers WR7, No FantasyPros ranks in the offseason",
    ],
    [
      "one has no rank, one is not out",
      early,
      none,
      "Not ranked by the Footballers, FantasyPros not out yet",
    ],
    [
      "one is not out, one failed",
      early,
      down,
      "FantasyPros not out yet, couldn't check Footballers",
    ],
    ["one still loading", () => ranked("WR9"), never, "FantasyPros WR9"],
  ])("when %s", async (_, pros, footballers, text) => {
    const container = line(pros, footballers);
    await waitFor(() => expect(container).toHaveTextContent(text));
    expect(container.textContent).toBe(text);
  });

  it("outlines only the stale rank with a dashed line", async () => {
    const container = line(
      () => ranked("WR9"),
      () => ready([ranking("WR", [entry("WR7", "p1")], { isStale: true })]),
    );
    await waitFor(() => expect(container).toHaveTextContent("Footballers"));
    const marked = container.querySelectorAll(".border-dashed");
    expect([...marked].map((m) => m.textContent)).toEqual([
      "Footballers WR7 (may be out of date)",
    ]);
  });

  it("says nothing while a panel could still rank them", async () => {
    const container = line(none, never);
    await waitFor(() => expect(getWaiverRanks).toHaveBeenCalledTimes(2));
    expect(container.textContent).toBe("");
  });
});
