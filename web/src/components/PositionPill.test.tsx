import { describe, expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { PositionPill } from "./PositionPill";

describe("PositionPill", () => {
  it("renders the position text", () => {
    render(<PositionPill position="QB" />);
    expect(screen.getByText("QB")).toBeInTheDocument();
  });

  it("renders unknown positions rather than hiding them", () => {
    render(<PositionPill position="LB" />);
    expect(screen.getByText("LB")).toBeInTheDocument();
  });
});
