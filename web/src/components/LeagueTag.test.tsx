import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import { LeagueDot, LeagueTag } from "./LeagueTag";

describe("LeagueTag", () => {
  it("shows the code and hides the decorative dot from assistive tech", () => {
    const { container } = render(<LeagueTag code="DW" hue={152} />);
    expect(screen.getByText("DW")).toBeInTheDocument();
    expect(container.querySelector("[aria-hidden='true']")).not.toBeNull();
  });

  it("exposes the full league name as a title when given", () => {
    render(<LeagueTag code="DW" hue={152} name="Dynasty Warriors" />);
    expect(screen.getByTitle("Dynasty Warriors")).toBeInTheDocument();
  });
});

describe("LeagueTag on waivers", () => {
  beforeEach(() => {
    vi.stubEnv("TZ", "America/Los_Angeles");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-05T18:00:00Z"));
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllEnvs();
  });

  it("shows W · day, with the full local clear time as hover title and screen-reader text", () => {
    render(
      <LeagueTag
        code="DW"
        hue={152}
        name="Dynasty Warriors"
        waivers={{ clearsAt: "2026-12-07T08:00:00+00:00" }}
      />,
    );
    expect(screen.getByText("W · Mon")).toBeVisible();
    const spoken = screen.getByText("On waivers until Mon, Dec 7, 12:00 AM");
    expect(spoken).toHaveClass("sr-only");
    expect(spoken.parentElement).toHaveAttribute(
      "title",
      "On waivers until Mon, Dec 7, 12:00 AM",
    );
  });

  it("shows a bare W when the clear time is unknown", () => {
    render(<LeagueTag code="DW" hue={152} waivers={{}} />);
    expect(screen.getByText("W")).toBeVisible();
    expect(screen.getByText("On waivers, clear time unknown")).toHaveClass(
      "sr-only",
    );
  });

  it("adds no waiver text for a free agent league", () => {
    render(<LeagueTag code="DW" hue={152} />);
    expect(screen.queryByText(/On waivers/)).not.toBeInTheDocument();
  });
});

describe("LeagueDot", () => {
  it("colours itself from the hue", () => {
    const { container } = render(<LeagueDot hue={200} />);
    expect(container.firstElementChild).toHaveStyle({
      backgroundColor: "hsl(200 65% 48%)",
    });
  });
});
