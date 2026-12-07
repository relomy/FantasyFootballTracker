import { MemoryRouter } from "react-router-dom";
import { describe, expect, it } from "vitest";
import { render, screen, within } from "@testing-library/react";
import { RosterList } from "./RosterList";
import type { Player, RosterSlot } from "@/types/dtos";

const player = (id: string, name: string, slot?: RosterSlot): Player => ({
  playerId: id,
  fullName: name,
  position: "WR",
  nflTeam: "SF",
  slot,
});

const row = (name: string) =>
  screen.getByText(name).closest("li") as HTMLElement;

describe("RosterList slot label", () => {
  it("labels starters, bench and reserve, and shows nothing for unknown", () => {
    render(
      <MemoryRouter>
        <RosterList
          players={[
            player("a", "Ann Starter", "starter"),
            player("b", "Ben Bench", "bench"),
            player("c", "Cy Reserve", "reserve"),
            player("d", "Di Unknown", "unknown"),
            player("e", "Ed Absent"),
          ]}
          statusOf={() => ({ label: "Active", tone: "muted", derived: true })}
        />
      </MemoryRouter>,
    );

    expect(within(row("Ann Starter")).getByText("Starter")).toBeTruthy();
    expect(within(row("Ben Bench")).getByText("Bench")).toBeTruthy();
    expect(within(row("Cy Reserve")).getByText("IR")).toBeTruthy();
    for (const name of ["Di Unknown", "Ed Absent"]) {
      const text = row(name).textContent ?? "";
      expect(text).not.toMatch(/Starter|Bench|IR/);
    }
  });
});
