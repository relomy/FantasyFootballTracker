import { beforeEach, describe, expect, it } from "vitest";
import { act, renderHook } from "@testing-library/react";
import { useViewingAs } from "./useViewingAs";

const league = { provider: "sleeper", leagueId: "L1" };
const teams = [{ teamId: "t1" }, { teamId: "t2" }];

beforeEach(() => localStorage.clear());

describe("useViewingAs", () => {
  it("starts unselected, never on the first team", () => {
    const { result } = renderHook(() => useViewingAs(league, teams));
    expect(result.current.teamId).toBeNull();
  });

  it("selects, persists across remounts, and clears", () => {
    const first = renderHook(() => useViewingAs(league, teams));
    act(() => first.result.current.select("t2"));
    expect(first.result.current.teamId).toBe("t2");
    first.unmount();

    const again = renderHook(() => useViewingAs(league, teams));
    expect(again.result.current.teamId).toBe("t2");
    act(() => again.result.current.clear());
    expect(again.result.current.teamId).toBeNull();
  });

  it("uses a single ownedByMe team until the user chooses another", () => {
    const { result } = renderHook(() => useViewingAs(league, teams, ["t1"]));
    expect(result.current.teamId).toBe("t1");
    act(() => result.current.select("t2"));
    expect(result.current.teamId).toBe("t2");
  });

  it("reads the stored choice for the new league when it changes", () => {
    localStorage.setItem("fft-viewing-as:sleeper:L2", "t1");
    const { result, rerender } = renderHook(
      ({ id }) => useViewingAs({ provider: "sleeper", leagueId: id }, teams),
      { initialProps: { id: "L1" } },
    );
    expect(result.current.teamId).toBeNull();
    rerender({ id: "L2" });
    expect(result.current.teamId).toBe("t1");
  });
});
