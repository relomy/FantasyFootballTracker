import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import type { LeagueState } from "@/lib/ownershipStates";
import { StateChip } from "./StateChip";

const META = { code: "DW", hue: 152 };
const chip = (s: Omit<LeagueState, "provider" | "leagueId">) =>
  render(
    <StateChip
      meta={META}
      state={{ provider: "sleeper", leagueId: "L1", ...s }}
    />,
  );

describe("StateChip", () => {
  beforeEach(() => {
    vi.stubEnv("TZ", "America/Los_Angeles");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllEnvs();
  });

  it("labels a free agent league", () => {
    chip({ state: "freeAgent" });
    expect(screen.getByText("Free agent")).toBeVisible();
  });

  it("labels a waiver league W · day, with the full local clear time for hover and screen readers", () => {
    chip({ state: "waivers", clearsAt: "2026-12-07T08:00:00Z" });
    expect(screen.getByText("W · Mon")).toBeVisible();
    expect(
      screen.getByText("On waivers until Mon, Dec 7, 12:00 AM"),
    ).toHaveClass("sr-only");
  });

  it("labels a league with no roster slot for the player", () => {
    chip({ state: "noRosterSlot" });
    expect(screen.getByText("No slot")).toBeVisible();
  });

  it("shows a plain ? for an unknown league, naming the reason for hover and screen readers", () => {
    chip({ state: "unknown", reason: "waiverStatusUnavailable" });
    expect(screen.getByText("?")).toBeVisible();
    expect(screen.getByText("Unknown · waiver status")).toHaveClass("sr-only");
    expect(screen.getByTitle("Unknown · waiver status")).toBeInTheDocument();
  });
});
