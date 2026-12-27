import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import type { ReactNode } from "react";
import * as api from "@/lib/apiClient";
import { LEAGUES, rosterWith } from "@/test/waiverRanksPage";
import { useMyTeams } from "./useMyTeams";

vi.mock("@/lib/apiClient");
const getRosters = vi.mocked(api.getRosters);

const [league] = LEAGUES as [(typeof LEAGUES)[number]];

function render() {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  );
  return renderHook(() => useMyTeams([league]), { wrapper }).result;
}

beforeEach(() => {
  localStorage.clear();
  vi.resetAllMocks();
});

describe("useMyTeams", () => {
  it("is loading, then your picked team", async () => {
    getRosters.mockResolvedValue(rosterWith("L1", ["p1"]));
    const result = render();
    expect(result.current.pending).toBe(true);
    expect(result.current.of(league)).toEqual({ state: "loading" });
    await waitFor(() => expect(result.current.pending).toBe(false));
    expect(result.current.of(league)).toMatchObject({
      state: "picked",
      teamId: "t1",
    });
    expect(result.current.nonePicked).toBe(false);
  });

  it("says none is picked anywhere when no team applies", async () => {
    const roster = rosterWith("L1", []);
    getRosters.mockResolvedValue({
      ...roster,
      teams: roster.teams.map((t) => ({
        ...t,
        team: { ...t.team, ownedByMe: false },
      })),
    });
    const result = render();
    await waitFor(() => expect(result.current.nonePicked).toBe(true));
    expect(result.current.noTeam).toHaveLength(1);
  });

  it("lists a league it couldn't read as failed, not as without a team", async () => {
    getRosters.mockRejectedValue(new Error("down"));
    const result = render();
    await waitFor(() => expect(result.current.failed).toHaveLength(1));
    expect(result.current.noTeam).toEqual([]);
    expect(result.current.nonePicked).toBe(false);
  });
});
