import { describe, expect, it } from "vitest";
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

describe("LeagueDot", () => {
  it("colours itself from the hue", () => {
    const { container } = render(<LeagueDot hue={200} />);
    expect(container.firstElementChild).toHaveStyle({
      backgroundColor: "hsl(200 65% 48%)",
    });
  });
});
