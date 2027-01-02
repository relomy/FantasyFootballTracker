import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import * as api from "@/lib/apiClient";
import { entry, ranking, ready } from "@/test/waiverRanksPage";
import type { ExpertPanel } from "@/types/dtos";
import { useExpertRanks } from "./useExpertRanks";

vi.mock("@/lib/apiClient");
const getWaiverRanks = vi.mocked(api.getWaiverRanks);

const lists = (...ranked: string[]) =>
  ready([
    ranking(
      "WR",
      ranked.map((rank) => entry(rank, "p1")),
    ),
    { position: "DST", state: "unavailable" },
  ]);

function ranksOf(playerId: string | undefined, position = "WR") {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  );
  return renderHook(() => useExpertRanks({ playerId, position }), { wrapper })
    .result;
}

beforeEach(() => {
  getWaiverRanks
    .mockReset()
    .mockImplementation(async (panel: ExpertPanel) =>
      panel === "fantasyPros" ? lists("WR9") : lists("WR2"),
    );
});

describe("useExpertRanks", () => {
  it("gives each panel its own rank", async () => {
    const ranks = ranksOf("p1");
    expect(ranks.current.fantasyPros).toEqual({ state: "pending" });
    await waitFor(() =>
      expect(ranks.current).toEqual({
        fantasyFootballers: {
          state: "ranked",
          rank: "WR2",
          stale: false,
          entry: entry("WR2", "p1"),
        },
        fantasyPros: {
          state: "ranked",
          rank: "WR9",
          stale: false,
          entry: entry("WR9", "p1"),
        },
      }),
    );
  });

  it.each([
    ["their own", "WR", true],
    ["another", "RB", false],
  ])(
    "marks a rank stale only when %s position's list is",
    async (_, stalePosition, stale) => {
      getWaiverRanks.mockImplementation(async (panel: ExpertPanel) =>
        panel === "fantasyPros"
          ? ready(
              [
                ranking("WR", [entry("WR9", "p1")], {
                  isStale: stalePosition === "WR",
                }),
                ranking("RB", [], { isStale: stalePosition === "RB" }),
              ],
              { isStale: true },
            )
          : lists("WR2"),
      );
      const ranks = ranksOf("p1");
      await waitFor(() =>
        expect(ranks.current).toMatchObject({
          fantasyPros: { state: "ranked", stale },
          fantasyFootballers: { state: "ranked", stale: false },
        }),
      );
    },
  );

  it.each([
    ["WR", "unranked"],
    ["DEF", "unchecked"],
  ])(
    "can't check only when the %s player's own list failed",
    async (position, state) => {
      const ranks = ranksOf("p2", position);
      await waitFor(() =>
        expect(ranks.current.fantasyFootballers).toEqual({ state }),
      );
    },
  );

  it("can't check a panel whose read failed", async () => {
    getWaiverRanks.mockRejectedValue(new Error("down"));
    const ranks = ranksOf("p1");
    await waitFor(() =>
      expect(ranks.current.fantasyPros).toEqual({ state: "unchecked" }),
    );
  });

  it("reads nothing for an Unmatched player", () => {
    ranksOf(undefined);
    expect(getWaiverRanks).not.toHaveBeenCalled();
  });
});
