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
    ["one still loading", () => ranked("WR9"), never, "FantasyPros WR9"],
  ])("when %s", async (_, pros, footballers, text) => {
    const container = line(pros, footballers);
    await waitFor(() => expect(container).toHaveTextContent(text));
    expect(container.textContent).toBe(text);
  });

  it("says nothing while a panel could still rank them", async () => {
    const container = line(none, never);
    await waitFor(() => expect(getWaiverRanks).toHaveBeenCalledTimes(2));
    expect(container.textContent).toBe("");
  });
});
