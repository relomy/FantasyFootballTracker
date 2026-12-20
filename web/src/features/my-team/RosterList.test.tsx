import { MemoryRouter } from "react-router-dom";
import { describe, expect, it } from "vitest";
import { render, screen, within } from "@testing-library/react";
import { RosterList } from "./RosterList";
import type { Player, RosterPlayer, RosterSlot } from "@/types/dtos";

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

const withInjury = (
  id: string,
  name: string,
  injuryStatus: RosterPlayer["injuryStatus"],
): RosterPlayer => ({ ...player(id, name), injuryStatus });

describe("RosterList injury status", () => {
  it("shows ? with the reason as tooltip for an unknown status, the badge for a known one, and nothing for known empty", () => {
    render(
      <MemoryRouter>
        <RosterList
          players={[
            withInjury("a", "Ann Unknown", {
              state: "unknown",
              reason: "readFailed",
            }),
            withInjury("b", "Ben Injured", { state: "known", value: "IR" }),
            withInjury("c", "Cy Healthy", { state: "known", value: null }),
          ]}
          statusOf={() => ({ label: "Active", tone: "muted", derived: true })}
        />
      </MemoryRouter>,
    );

    const unknown = within(row("Ann Unknown")).getByText("?").parentElement;
    expect(unknown).toHaveAttribute(
      "title",
      "Injury status couldn't be checked: Injury catalog couldn't be read",
    );
    const injured = within(row("Ben Injured")).getByText("IR").parentElement;
    expect(injured).toHaveAttribute("title", "Injured reserve");
    const healthy = row("Cy Healthy");
    expect(within(healthy).queryByText("?")).toBeNull();
    expect(within(healthy).queryByText(/Injury/)).toBeNull();
  });
});

describe("RosterList column alignment", () => {
  it("gives team, slot and status fixed non-shrinking cells on every row, badge or not", () => {
    render(
      <MemoryRouter>
        <RosterList
          players={[
            {
              ...withInjury("a", "Ann Injured", {
                state: "known",
                value: "IR",
              }),
              slot: "reserve",
            },
            player("b", "Ben Long Name Of Considerable Length", "starter"),
            player("c", "Cy Unknown", "unknown"),
          ]}
          statusOf={() => ({ label: "Active", tone: "muted", derived: true })}
        />
      </MemoryRouter>,
    );

    for (const name of [
      "Ann Injured",
      "Ben Long Name Of Considerable Length",
      "Cy Unknown",
    ]) {
      for (const col of ["team", "slot", "status"]) {
        const cell = row(name).querySelector(`[data-col="${col}"]`);
        expect(cell?.className).toMatch(/\bshrink-0\b/);
        expect(cell?.className).toMatch(/\bw-\d+\b/);
      }
    }
  });

  it("lets a long unbroken name break so it cannot widen the row past the viewport", () => {
    render(
      <MemoryRouter>
        <RosterList
          players={[player("a", "Bartholomew", "starter")]}
          statusOf={() => ({ label: "Active", tone: "muted", derived: true })}
        />
      </MemoryRouter>,
    );

    expect(screen.getByRole("link", { name: "Bartholomew" }).className).toMatch(
      /\bwrap-anywhere\b/,
    );
  });
});
