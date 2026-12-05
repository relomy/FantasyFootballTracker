import { beforeEach, describe, expect, it } from "vitest";
import { act, renderHook } from "@testing-library/react";
import { useViewingAs, viewingAsTeam } from "./useViewingAs";

const league = { provider: "sleeper", leagueId: "L1" };
const team = (teamId: string, ownedByMe = false) => ({ teamId, ownedByMe });
const teams = [team("t1"), team("t2"), team("t3")];
const pick = (leagueId: string, teamId: string) =>
  localStorage.setItem(`fft-viewing-as:sleeper:${leagueId}`, teamId);

beforeEach(() => localStorage.clear());

describe("useViewingAs", () => {
  it("starts unselected, never on the first team", () => {
    expect(
      renderHook(() => useViewingAs(league, teams)).result.current.teamId,
    ).toBeNull();
    expect(
      renderHook(() => useViewingAs(league, [])).result.current.teamId,
    ).toBeNull();
  });

  it("selects, persists per league across remounts, and clears", () => {
    const first = renderHook(() => useViewingAs(league, teams));
    act(() => first.result.current.select("t2"));
    expect(first.result.current.teamId).toBe("t2");
    first.unmount();

    const other = { ...league, leagueId: "L2" };
    expect(
      renderHook(() => useViewingAs(other, teams)).result.current.teamId,
    ).toBeNull();

    const again = renderHook(() => useViewingAs(league, teams));
    expect(again.result.current.teamId).toBe("t2");
    act(() => again.result.current.clear());
    expect(again.result.current.teamId).toBeNull();
    expect(
      renderHook(() => useViewingAs(league, teams)).result.current.teamId,
    ).toBeNull();
  });

  it("uses the single owned-by-me team until the user picks another", () => {
    const flagged = [team("t1", true), team("t2")];
    const { result } = renderHook(() => useViewingAs(league, flagged));
    expect(result.current.teamId).toBe("t1");
    act(() => result.current.select("t2"));
    expect(result.current.teamId).toBe("t2");
  });

  it("does not guess when several teams are owned-by-me", () => {
    const both = [team("t1", true), team("t2", true)];
    expect(
      renderHook(() => useViewingAs(league, both)).result.current.teamId,
    ).toBeNull();
  });

  it("ignores a stale pick without deleting it", () => {
    pick("L1", "gone");
    const { result, rerender } = renderHook(
      ({ list }) => useViewingAs(league, list),
      { initialProps: { list: [team("t1", true), team("t2")] } },
    );
    expect(result.current.teamId).toBe("t1");
    rerender({ list: [team("t1", true), team("gone")] });
    expect(result.current.teamId).toBe("gone");
  });

  it("reads the stored pick for the new league when it changes", () => {
    pick("L2", "t1");
    const { result, rerender } = renderHook(
      ({ id }) => useViewingAs({ provider: "sleeper", leagueId: id }, teams),
      { initialProps: { id: "L1" } },
    );
    expect(result.current.teamId).toBeNull();
    rerender({ id: "L2" });
    expect(result.current.teamId).toBe("t1");
  });
});

describe("viewingAsTeam", () => {
  it("applies the same rule in each league independently", () => {
    pick("L1", "t3");
    pick("L2", "gone");
    const L2 = { ...league, leagueId: "L2" };
    const L3 = { ...league, leagueId: "L3" };
    expect(viewingAsTeam(league, [team("t1", true), team("t3")])).toBe("t3");
    expect(viewingAsTeam(L2, [team("t1", true), team("t2")])).toBe("t1");
    expect(viewingAsTeam(L3, teams)).toBeNull();
    expect(viewingAsTeam(L2, teams)).toBeNull();
    expect(localStorage.getItem("fft-viewing-as:sleeper:L2")).toBe("gone");
  });

  it("sees the pick made in the single-league view", () => {
    const { result } = renderHook(() => useViewingAs(league, teams));
    act(() => result.current.select("t2"));
    expect(viewingAsTeam(league, teams)).toBe("t2");
  });
});
